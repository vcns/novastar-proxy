# Requirements Specification

## NovaStar Virtual COM-to-TCP Proxy for Windows

Version 1.0 · Draft for implementation · 20 October 2026

> Implementation decisions taken against this specification (see the README for details): com0com 2.2.2.0 is the virtual COM driver (installed separately; the application creates and removes port pairs itself through one elevated helper step); C# on .NET 10, published as one self-contained executable; new COM ports are allocated above every number already used or reserved on the PC, one per target server and port; a controller that closes a new connection is reported as "port in use"; no automatic reconnection in this release.

## 1. Purpose

Develop a lightweight Windows system-tray application that exposes a local virtual COM port to a Windows application, such as NovaLCT, and transparently forwards serial data to and from a remote NovaStar controller over TCP/IP.

The primary use case is remote programming and management of a NovaStar NovaPro UHD Jr controller that is accessible over the network on TCP port 5200, but which NovaLCT expects to communicate with through a local COM port.

The application must allow the user to establish and terminate connections on demand, without modifying the existing controller configuration or the existing Network Monitoring implementation.

### 1.1 Design principles

- Simple to operate: Start and stop connections from the Windows system tray.
- Transparent transport: Forward binary data without interpreting, modifying or reconstructing NovaStar protocol messages.
- One-to-one mapping: Each configured target server, TCP port and local COM port forms a single connection profile.
- On-demand connectivity: Do not connect to the remote controller until the user explicitly starts the relevant profile.
- Minimal installation: Prefer a self-contained Windows executable, avoiding unnecessary runtime and third-party dependencies.
- Preserve existing operation: Do not modify the controller's configuration, existing COM ports or the user's Network Monitoring scripts.

## 2. Proposed architecture

```
NovaLCT                      Existing Windows programming application
   │
Virtual COM port             e.g. COM2 · Provided by a Windows virtual serial driver
   │
NovaStar Proxy               System-tray application · Bidirectional byte forwarding
   │
TCP connection               Configured target IP address or hostname and port
   │
Remote NovaStar controller   NovaPro UHD Jr · TCP port 5200
```

Important implementation constraint: A normal Windows application cannot create a genuine COM port on its own. A virtual serial-port driver or an existing virtual COM-port solution is required. The application must integrate with that component. Whether the driver can be bundled, installed automatically or must be installed separately is an implementation decision.

## 3. Functional requirements

### FR-01: Windows system-tray application

The application shall run as a Windows desktop application with an icon in the Windows notification area (system tray).

It shall:

- Start without displaying a main application window.
- Display a context menu when the user right-clicks the tray icon.
- Remain running in the background until the user exits.
- Provide clear visual or textual indication of the current connection state.
- Avoid requiring a command prompt or terminal for normal operation.

### FR-02: System-tray context menu

The right-click menu shall provide the following structure.

```
Settings ▸ GUI
Start    ▸ COM2   Connected
           COM9   Stopped
Exit
```

Illustrative menu. Port names and status labels are examples.

| Menu item | Required behavior |
| --- | --- |
| Settings → GUI | Open the configuration window. |
| Start → COMx | Start the connection profile associated with the selected local COM port. |
| Active connection | Show its current state and provide a way to stop or disconnect it. |
| Exit | Terminate active connections, release resources and exit the application. |

The Start submenu shall be generated dynamically from configured profiles. Only enabled profiles shall be available to start.

For an active profile, the application shall expose a Stop or Disconnect action, either by changing the menu label or through a corresponding submenu entry. Users must not have to terminate the application to release TCP port 5200.

### FR-03: Settings window

The Settings → GUI option shall open a configuration window containing a list of connection profiles.

Each profile shall contain the following fields:

| Field | Type | Description |
| --- | --- | --- |
| Enabled | Checkbox | Determines whether the profile is available for use. |
| Target Server | Text | Remote controller IP address or hostname. |
| Target Port | Integer | TCP port on the remote controller, normally 5200. |
| Local COM Port | Selection | Local virtual COM port exposed to NovaLCT. |

Each row represents a one-to-one mapping between a local COM port and a remote TCP endpoint.

Example configuration:

| Enabled | Target Server | Target Port | Local COM Port |
| --- | --- | --- | --- |
| ☑ | 192.168.10.50 | 5200 | COM2 |
| ☑ | 192.168.10.51 | 5200 | COM9 |
| ☐ | controller.example.net | 5200 | COM10 |

These are illustrative values, not actual controller addresses.

The window shall provide the following controls:

- Add: Create a new connection profile.
- Remove: Delete the selected profile, subject to the active-connection safeguards.
- Save: Validate and persist all configuration changes.
- Close: Close the Settings window.

The Close button shall not implicitly save unsaved changes. If unsaved changes exist, the application should prompt the user to save or discard them.

### FR-04: Profile management

The user shall be able to add and remove connection profiles without editing a configuration file manually.

The application shall enforce the following rules:

1. Every profile must have a target server, target TCP port and local COM port.
2. Each local COM port may be assigned to no more than one profile.
3. Each profile must map to exactly one target server and TCP port.
4. The same target endpoint may be used by multiple profiles only if the application's session-lock controls can prevent conflicting connections.
5. Disabled profiles shall remain saved but shall not be available through Start.
6. An active profile shall not be removable or editable in a way that changes its connection parameters until it has been disconnected.
7. The application shall validate port numbers and reject invalid or incomplete configuration.

The COM port selector should enumerate available ports and distinguish virtual ports managed by the application from unrelated physical COM ports where the underlying driver supports that distinction.

### FR-05: Save and load configuration

The application shall save configuration locally on the Windows workstation.

Requirements:

- Configuration shall persist across application restarts and Windows reboots.
- Configuration shall load automatically when the application starts.
- Saving shall validate the entire configuration before committing changes.
- A failed save shall not corrupt or replace the last valid configuration.
- The configuration format shall be human-readable where practical, such as JSON.
- The application shall not store credentials because the proposed TCP connection does not require application-level authentication in the current scope.

### FR-06: Start a connection

When the user selects Start → COMx, the application shall:

1. Verify that the selected profile is enabled and valid.
2. Confirm that the corresponding virtual COM-port infrastructure is available.
3. Establish a single TCP connection to the configured target server and port.
4. Associate the local COM-port data stream with that TCP connection.
5. Forward data in both directions without modifying the payload.
6. Update the tray menu and status to indicate the connection state.
7. Report connection failures in a way the user can understand.

The application shall not open TCP connections for all configured profiles at startup.

The user must explicitly initiate each connection.

### FR-07: Bidirectional data forwarding

The proxy shall provide transparent, bidirectional byte-stream forwarding.

- Bytes written by NovaLCT to the local COM port shall be forwarded to the configured TCP connection.
- Bytes received from the TCP connection shall be forwarded to the local COM port.
- Data shall not be interpreted as NovaStar commands or registers.
- The proxy shall not add, remove or alter protocol headers, checksums, serial numbers or payloads.
- The implementation shall handle fragmented TCP reads, partial writes and data arriving in multiple chunks.
- The implementation shall not assume that one TCP read corresponds to one complete NovaStar message.
- The bridge shall preserve byte ordering in each direction.

The application should handle serial configuration requested by NovaLCT, including baud rate, data bits, parity and stop bits, to the extent supported by the chosen virtual COM driver. These settings must not be assumed to control the remote TCP transport's physical characteristics.

### FR-08: Disconnect and cleanup

When a connection is stopped, the application shall:

- Close the TCP socket.
- Release any resources held by the virtual COM-port interface.
- Stop forwarding data.
- Update the connection state.
- Allow the profile to be started again.
- Ensure that an abrupt disconnect does not leave the application permanently believing the port is occupied.

The application shall handle TCP timeouts, connection resets, network failures, application shutdown and remote controller unavailability.

It shall not reconnect indefinitely without user awareness. If automatic reconnection is implemented, it must be configurable and must not silently compete with Network Monitoring for the controller's session.

## 4. Connection management and session locking

### FR-09: Single-session protection

The NovaStar UHD Jr's TCP port 5200 is understood to behave as a single-session serial-over-TCP bridge rather than a conventional multi-client server. The application must account for this behavior.

Requirements:

- Only one active proxy connection shall be permitted to a given controller endpoint at a time.
- The application shall prevent two local profiles from opening concurrent connections to the same endpoint.
- The application shall detect and report connection failures caused by an existing session where possible.
- On disconnect, the application shall close the socket cleanly and allow a short configurable release interval before attempting another connection.
- The application shall not automatically terminate another application's connection.

The application cannot reliably determine whether an independent client, such as Network Monitoring, owns the remote session unless that client participates in a coordination mechanism. Therefore, connection conflicts must be handled conservatively.

### FR-10: Network Monitoring operational handover

The current operating procedure requires Network Monitoring to be paused before NovaLCT is used.

The initial release shall:

- Display a reminder when the user starts a profile, advising that conflicting Network Monitoring must be paused.
- Provide a clear connection status so the user knows when the proxy has connected and when it has disconnected.
- Avoid making any changes to Network Monitoring configuration or polling schedules.

Integration with Network Monitoring to automate the pause and resume process may be considered as a future enhancement, but is not required for the first release.

## 5. Non-functional requirements

### NFR-01: Platform compatibility

- Target operating system: Windows 10 and Windows 11, subject to support for the selected virtual COM driver.
- The application shall support the architecture of the target Windows installation, with 64-bit Windows as the preferred initial target.
- It shall not require administrative privileges for routine operation unless required by driver installation or the chosen implementation.
- It shall not interfere with existing COM3 through COM8 devices.

### NFR-02: Minimal dependencies and deployment

The preferred delivery model is a self-contained executable that can be deployed without installing Python or other language runtimes separately.

Implementation options, in order of preference:

1. A self-contained application using a suitable existing virtual COM driver.
2. A packaged application that installs or configures a supported virtual COM driver when required.
3. A separate driver installation followed by a portable or self-contained proxy executable.

The virtual COM driver is the principal dependency that may prevent a completely portable, dependency-free implementation. Driver signing, installation permissions, supported Windows versions and licensing must be assessed before selecting the implementation.

The application shall not require an internet connection for normal operation.

### NFR-03: Reliability

- The application shall remain responsive while connections are starting, running or closing.
- Network operations shall not block the GUI thread.
- The application shall handle remote host unavailability without crashing.
- The application shall release its resources when exiting.
- A failed profile shall not prevent other configured profiles from being managed.
- Configuration changes shall not silently interrupt active connections.

### NFR-04: Performance

The application shall introduce minimal additional latency and overhead between the COM interface and the TCP connection.

It shall:

- Use asynchronous or appropriately threaded I/O.
- Support continuous bidirectional byte streams.
- Avoid unnecessary polling, protocol decoding or payload transformations.
- Avoid imposing arbitrary application-level message boundaries.

### NFR-05: Diagnostics and logging

The application shall provide enough diagnostic information to troubleshoot connection failures.

At minimum, record:

- Application start and exit.
- Profile started and stopped.
- Target server and port.
- Local COM port.
- Connection success or failure.
- Connection termination and error reason.
- Bytes forwarded in each direction.
- Timestamps for relevant events.

Binary payload logging shall be disabled by default. If added for diagnostics, it must be explicitly enabled because the application may carry configuration commands and other sensitive operational data.

The application should offer a simple way to view or open its log file.

### NFR-06: Security

- The application shall only connect to explicitly configured target endpoints.
- It shall not listen on a network port or expose a network service of its own.
- It shall not accept arbitrary remote commands.
- It shall validate configuration values before connecting.
- It shall not silently change Windows firewall settings.
- Logs shall avoid exposing unnecessary sensitive payload data.

The TCP connection itself shall be treated as unencrypted unless the target device or an external tunnel provides encryption. The application shall not claim to secure the controller's protocol beyond the protections supplied by the underlying network.

## 6. Configuration data model

Each connection profile should be stored as a distinct record.

| Property | Required | Example |
| --- | --- | --- |
| Enabled | Yes | `true` |
| Target server | Yes | `192.168.10.50` |
| Target port | Yes | `5200` |
| Local COM port | Yes | `COM2` |

A unique internal profile identifier may be added for reliable configuration management, but is not essential to the user-facing interface.

The application shall support multiple profiles, with the number of profiles limited by the available virtual COM-port infrastructure and the single-session restrictions of each target.

## 7. Out of scope for the initial release

The following capabilities are explicitly excluded unless added to a later version:

- Implementing or interpreting NovaStar register commands.
- Reading or writing controller memory directly.
- Replacing the existing Network Monitoring templates or polling scripts.
- Automatically pausing and resuming Network Monitoring.
- Discovering NovaStar controllers automatically.
- Providing a remote access server or accepting inbound connections.
- Managing the controller's configuration or changing its LAN/USB communication preference.
- Implementing NovaLCT functionality within the proxy itself.

The initial release is a transport bridge only.

## 8. Acceptance criteria

The application shall be considered ready for initial release when the following tests pass.

1. **Configuration management.** Add, edit, enable, disable and remove profiles. Save and restart the application, then confirm that the configuration persists.
2. **One-to-one mapping.** Configure multiple distinct local COM ports and target endpoints. Confirm that each profile connects only to its assigned endpoint.
3. **COM port preservation.** Confirm that the existing physical COM3 through COM8 devices remain functional and their configuration is unchanged.
4. **On-demand connection.** Launch the application and confirm that no TCP connections are made until a profile is explicitly started.
5. **Bidirectional forwarding.** Verify that bytes sent through the virtual COM port arrive unchanged at the TCP endpoint, and that bytes received over TCP are delivered unchanged to the COM side.
6. **NovaLCT compatibility.** Confirm that NovaLCT can open the configured virtual COM port, establish communication with the remote UHD Jr, and perform supported read operations.
7. **Session exclusivity.** Attempt a conflicting connection to the same controller and verify that the application reports the problem without silently disrupting the existing session.
8. **Disconnect and reconnect.** Stop the connection, confirm that TCP resources are released, and successfully start the same profile again.
9. **Failure handling.** Test an unreachable host, a refused connection, a remote disconnect and an interrupted network. Confirm that the GUI remains responsive.
10. **Application exit.** Exit with an active connection and verify that sockets and application-owned resources are released.
11. **Deployment.** Install or deploy the application on a supported Windows workstation and verify that the documented driver and dependency requirements are met.

## 9. Implementation recommendation

I recommend implementing the first version as a small, self-contained Windows application with a separate virtual COM driver.

The implementation should be divided into four components:

1. Tray interface: Context menu, settings window, profile management and connection status.
2. Configuration manager: Validation, persistence and profile lifecycle.
3. Transport engine: Bidirectional COM-to-TCP forwarding, connection handling, session exclusivity and diagnostics.
4. Virtual COM integration: Creation or configuration of the local serial interface through a supported Windows driver.

A language such as C# with .NET would be a good candidate for the Windows GUI, system tray integration and asynchronous TCP networking. A self-contained deployment is possible, although the virtual COM driver remains a separate consideration. Python is also viable if a packaged executable is preferred and the driver integration is practical.

### Key implementation risk

The greatest technical uncertainty is not TCP forwarding. It is whether NovaLCT's serial communication behavior can be reproduced through the selected virtual COM driver and bridge. A successful connection using your existing Python protocol library does not prove that NovaLCT's discovery and programming workflow will work unchanged.

The first development milestone should therefore be a proof of concept that exposes a virtual COM port and successfully performs a read-only NovaLCT session against the UHD Jr, before investing in the complete tray application.

## 10. Decisions to confirm before development

The specification is sufficiently detailed to begin design and prototyping. Three decisions remain:

- Virtual COM implementation: Use an existing driver or develop a dedicated virtual serial driver. Reusing a supported driver is preferable if its licensing and deployment model are suitable.
- Connection lifecycle: The COM port should remain available to Windows, while the TCP connection is opened only when the user starts the profile. The implementation must confirm how the selected driver supports this lifecycle.
- Multiple active profiles: The application should support multiple configured profiles, but simultaneous active connections should be allowed only when they target different endpoints and the driver supports the arrangement.

The recommended first release is deliberately narrow: configure profiles, start and stop individual COM-to-TCP connections, forward bytes transparently, provide diagnostics and prove NovaLCT compatibility. Automated Network Monitoring coordination and other enhancements can follow after that works reliably.
