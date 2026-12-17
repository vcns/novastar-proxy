using System.Diagnostics;
using System.Security.Principal;
using System.ServiceProcess;
using Microsoft.Win32;
using Vcns.VirtualCom.Bridge;

namespace NovaStarProxy.Setup;

/// <summary>
/// What Setup runs with administrator rights around copying the program file. Before: close running copies and stop
/// the server-mode service, which holds the file open. After: point the service and its firewall rules at the
/// installed program, start it again, and remove the copy versions 1.0 and 1.1 used. On uninstall: remove the
/// service if it runs the program being removed. Each step writes what it did to standard output, which Setup copies
/// into its log.
/// </summary>
internal sealed class SetupSteps(BridgeEdition edition, TextWriter output)
{
    public const string PrepareArgument = "--setup-prepare";
    public const string FinishArgument = "--setup-finish";
    public const string UninstallArgument = "--setup-uninstall";

    public const int Succeeded = 0;
    public const int Failed = 1;

    /// <summary>Prepare closed a copy running in Setup's own Windows session; a silent update starts it again.</summary>
    public const int ClosedRunningCopy = 2;

    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan ServiceTimeout = TimeSpan.FromSeconds(30);

    // Named as the bridge's ServerLocations and BridgeApp name them for this edition.
    private string ServiceName => edition.DataFolderName + "Server";
    private string FirewallRuleName => edition.ProductName + " server";
    private string InstanceMutexName => $@"Local\{edition.DataFolderName}.Instance";
    private string ExitEventName => $@"Local\{edition.DataFolderName}.Exit";
    private string ProcessName => Path.GetFileNameWithoutExtension(Installation.ProgramFileName);

    /// <summary>Runs the step named by <paramref name="args"/>, if it names one.</summary>
    public static bool TryRun(string[] args, BridgeEdition edition, out int exitCode)
    {
        exitCode = Failed;
        if (args.Length != 1 || args[0] is not (PrepareArgument or FinishArgument or UninstallArgument))
            return false;

        var steps = new SetupSteps(edition, Console.Out);
        try
        {
            if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
            {
                steps.Say($"{args[0]} is run by Setup, with administrator rights.");
                return true;
            }
            exitCode = args[0] switch
            {
                PrepareArgument => steps.Prepare(),
                FinishArgument => steps.Finish(),
                _ => steps.Uninstall(),
            };
        }
        catch (Exception ex)
        {
            steps.Say($"{args[0]} failed: {ex}");
            exitCode = Failed;
        }
        return true;
    }

    private int Prepare()
    {
        var closedHere = CloseRunningCopies();
        return !StopService() ? Failed : closedHere ? ClosedRunningCopy : Succeeded;
    }

    private int Finish()
    {
        var program = Environment.ProcessPath ?? throw new InvalidOperationException("Can't determine this program's path.");
        // The service runs this file with LocalService's rights, so it must be one standard users can't replace.
        if (!Installation.IsInProgramFiles(program))
        {
            Say($"{FinishArgument} must be run from the installed program in Program Files, not {program}.");
            return Failed;
        }

        var ok = true;
        if (ServiceExists())
        {
            var previous = ServiceProgram();
            if (!Installation.SamePath(previous, program))
            {
                ok &= Run("sc.exe", ["config", ServiceName, "binPath=", $"\"{program}\" --service"]) == 0;
                // Each rule lets only the program it names accept connections, so it must name the new one.
                Run("netsh.exe", ["advfirewall", "firewall", "set", "rule", $"name={FirewallRuleName}", "new", $"program={program}"]);
                Say(ok
                    ? $"Server mode now runs {program}, instead of {previous}."
                    : $"Server mode still runs {previous}: its service couldn't be changed.");
            }
            ok &= StartService();
        }
        else
        {
            Say("Server mode isn't on.");
        }
        RemoveLegacyCopy(program);
        return ok ? Succeeded : Failed;
    }

    private int Uninstall()
    {
        CloseRunningCopies();
        var program = Environment.ProcessPath;
        if (!ServiceExists())
            return Succeeded;
        if (!Installation.SamePath(ServiceProgram(), program))
        {
            Say($"Server mode runs {ServiceProgram()}, not the program being removed, so it's left as it is.");
            return Succeeded;
        }

        var ok = StopService();
        ok &= Run("sc.exe", ["delete", ServiceName]) == 0;
        Run("netsh.exe", ["advfirewall", "firewall", "delete", "rule", $"name={FirewallRuleName}"]);
        Say(ok
            ? "Removed the server-mode service and its firewall rules. The server settings stay in %ProgramData%\\NovaStarProxy."
            : "The server-mode service couldn't be removed completely; see above.");
        return ok ? Succeeded : Failed;
    }

    /// <summary>
    /// Asks the copy in this Windows session to exit, which closes its connections cleanly, then stops any copy that's
    /// still running: in another user's session, version 1.0 (which doesn't listen), or one that didn't close in time.
    /// </summary>
    /// <returns>True if a copy was running in this session.</returns>
    private bool CloseRunningCopies()
    {
        var runningHere = MutexExists(InstanceMutexName);
        if (runningHere)
        {
            if (EventWaitHandle.TryOpenExisting(ExitEventName, out var exit))
            {
                using (exit)
                    exit.Set();
                Say("Asked NovaStar Proxy to close.");
            }
            Say(WaitUntil(() => !MutexExists(InstanceMutexName), CloseTimeout)
                ? "NovaStar Proxy closed."
                : $"NovaStar Proxy didn't close within {CloseTimeout.TotalSeconds:0} seconds.");
        }

        using var self = Process.GetCurrentProcess();
        foreach (var process in Process.GetProcessesByName(ProcessName))
        {
            using (process)
            {
                // Session 0 is the server-mode service, which StopService stops.
                if (process.Id == self.Id || process.SessionId == 0)
                    continue;
                try
                {
                    process.Kill();
                    process.WaitForExit(TimeSpan.FromSeconds(10));
                    Say($"Stopped NovaStar Proxy in Windows session {process.SessionId} (process {process.Id}).");
                }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
                {
                    // It exited in the meantime, or can't be stopped; Setup's own check for files in use is next.
                    Say($"Couldn't stop process {process.Id}: {ex.Message}");
                }
            }
        }
        return runningHere;
    }

    private bool StopService()
    {
        if (!ServiceExists())
        {
            Say("Server mode isn't on.");
            return true;
        }

        using var service = new ServiceController(ServiceName);
        try
        {
            if (service.Status != ServiceControllerStatus.Stopped)
            {
                if (service.Status != ServiceControllerStatus.StopPending)
                    service.Stop();
                service.WaitForStatus(ServiceControllerStatus.Stopped, ServiceTimeout);
                Say("Stopped the server-mode service.");
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ServiceProcess.TimeoutException)
        {
            Say($"Couldn't stop the server-mode service: {ex.Message}");
            return false;
        }

        // Windows reports a service stopped a moment before its process exits and releases the program file.
        if (!WaitUntil(() => !ServiceProcessRunning(), TimeSpan.FromSeconds(15)))
        {
            Say("The server-mode service's process is still running.");
            return false;
        }
        return true;
    }

    private bool StartService()
    {
        using var service = new ServiceController(ServiceName);
        try
        {
            if (service.StartType == ServiceStartMode.Disabled)
            {
                Say("The server-mode service is disabled, so it wasn't started.");
                return true;
            }
            if (service.Status != ServiceControllerStatus.Running)
            {
                service.Start();
                service.WaitForStatus(ServiceControllerStatus.Running, ServiceTimeout);
            }
            Say("The server-mode service is running.");
            return true;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ServiceProcess.TimeoutException)
        {
            Say($"Couldn't start the server-mode service: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Removes the program from <see cref="Installation.LegacyDirectory"/>, with the marker server mode leaves beside
    /// its copy, unless the service still runs it.
    /// </summary>
    private void RemoveLegacyCopy(string program)
    {
        var folder = Installation.LegacyDirectory;
        var legacy = Path.Combine(folder, Installation.ProgramFileName);
        if (!File.Exists(legacy) || Installation.SamePath(legacy, program))
            return;
        if (ServiceExists() && Installation.SamePath(ServiceProgram(), legacy))
        {
            Say($"Kept {legacy}, because server mode still runs it.");
            return;
        }
        try
        {
            File.Delete(legacy);
            File.Delete(Path.Combine(folder, "service-copy.txt"));
            if (!Directory.EnumerateFileSystemEntries(folder).Any())
                Directory.Delete(folder);
            Say($"Removed the earlier copy in {folder}.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Say($"Couldn't remove the earlier copy in {folder}: {ex.Message}");
        }
    }

    private bool ServiceExists() => ServiceController.GetServices().Any(s =>
    {
        using (s)
            return string.Equals(s.ServiceName, ServiceName, StringComparison.OrdinalIgnoreCase);
    });

    /// <summary>The program the service runs, from its command line in the registry.</summary>
    private string? ServiceProgram()
    {
        using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{ServiceName}");
        return key?.GetValue("ImagePath") is string commandLine ? ProgramOf(commandLine) : null;
    }

    /// <summary>The program in a service command line such as <c>"C:\Program Files\…\NovaStarProxy.exe" --service</c>.</summary>
    internal static string ProgramOf(string commandLine)
    {
        var text = Environment.ExpandEnvironmentVariables(commandLine).Trim();
        if (text.StartsWith('"'))
        {
            var end = text.IndexOf('"', 1);
            return end > 0 ? text[1..end] : text[1..];
        }
        var exe = text.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        return exe >= 0 ? text[..(exe + 4)] : text.Split(' ')[0];
    }

    private bool ServiceProcessRunning()
    {
        foreach (var process in Process.GetProcessesByName(ProcessName))
        {
            using (process)
            {
                if (process.SessionId == 0)
                    return true;
            }
        }
        return false;
    }

    private static bool MutexExists(string name)
    {
        if (!Mutex.TryOpenExisting(name, out var mutex))
            return false;
        mutex.Dispose();
        return true;
    }

    private static bool WaitUntil(Func<bool> condition, TimeSpan timeout)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!condition())
        {
            if (stopwatch.Elapsed > timeout)
                return false;
            Thread.Sleep(250);
        }
        return true;
    }

    private int Run(string program, IReadOnlyList<string> arguments)
    {
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, program))
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new InvalidOperationException($"{program} didn't start.");
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        var text = (stdout.Result + stderr.Result).Trim();
        Say($"{program} {string.Join(' ', arguments)}: exit code {process.ExitCode}{(text.Length > 0 ? ". " + text : "")}");
        return process.ExitCode;
    }

    private void Say(string message)
    {
        output.WriteLine(message);
        output.Flush();
    }
}
