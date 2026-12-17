<#
.SYNOPSIS
    Downloads the signed virtual COM driver package from the virtual-com release the submodule is pinned to, checks
    it, and unpacks it for the build to embed.
.DESCRIPTION
    The submodule must be checked out at a virtual-com release tag, so that the bridge code and the driver come from
    the same release. The downloaded files must match the release's SHA256SUMS.txt, and the package must be signed
    with the release's certificate (or, if the release has none, with one Windows trusts).

    Needs the GitHub CLI, signed in or with GH_TOKEN set. Then build with the package embedded:

        scripts\Get-DriverPackage.ps1
        dotnet publish src/NovaStarProxy -p:PublishProfile=win-x64 -p:VirtualComPackageDir=artifacts\virtual-com\package\

    In GitHub Actions it also writes the step outputs dir, package-dir, driver-version and self-signed.
#>
param(
    [string] $Destination = (Join-Path (Split-Path $PSScriptRoot -Parent) 'artifacts\virtual-com')
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$submodule = Join-Path $root 'external\virtual-com'
$repository = 'vcns/virtual-com'

[xml] $props = Get-Content (Join-Path $submodule 'Directory.Build.props')
$version = $props.SelectSingleNode('/Project/PropertyGroup/VersionPrefix').InnerText
$tag = "v$version"

$head = git -C $submodule rev-parse HEAD
if ($LASTEXITCODE -ne 0) { throw 'external/virtual-com is missing. Run: git submodule update --init' }
$tagCommit = gh api "repos/$repository/commits/$tag" --jq .sha
if ($LASTEXITCODE -ne 0) { throw "virtual-com has no $tag tag. Pin external/virtual-com to a virtual-com release." }
if ($head -ne $tagCommit) {
    throw "external/virtual-com is at $($head.Substring(0, 7)), not at virtual-com's $tag ($($tagCommit.Substring(0, 7))). Pin it to a release tag, so the bridge and the driver come from the same release."
}

# The certificate is in a release only while releases are signed with the project's own, self-signed one.
$assets = @(gh release view $tag -R $repository --json assets --jq '.assets[].name')
if ($LASTEXITCODE -ne 0) { throw "virtual-com has no published $tag release." }
$package = "vcnsvcom-driver-package-$version.zip"
$certificate = 'vcom-test-signing.cer'
$selfSigned = $certificate -in $assets
$files = @($package, 'vcomctl.exe') + @(if ($selfSigned) { $certificate })
foreach ($name in $files + 'SHA256SUMS.txt') {
    if ($name -notin $assets) { throw "virtual-com's $tag release has no $name." }
}

if (Test-Path $Destination) { Remove-Item $Destination -Recurse -Force }
New-Item -ItemType Directory $Destination | Out-Null
$patterns = foreach ($name in $files + 'SHA256SUMS.txt') { '--pattern', $name }
gh release download $tag -R $repository --dir $Destination @patterns
if ($LASTEXITCODE -ne 0) { throw "Downloading virtual-com's $tag release failed." }

$sums = @{}
foreach ($line in Get-Content (Join-Path $Destination 'SHA256SUMS.txt')) {
    $hash, $name = $line -split ' \*', 2
    if ($name) { $sums[$name] = $hash }
}
foreach ($name in $files) {
    $actual = (Get-FileHash (Join-Path $Destination $name) -Algorithm SHA256).Hash
    if ($actual -ne $sums[$name]) { throw "$name doesn't match the checksum in virtual-com's SHA256SUMS.txt." }
}

$packageDir = Join-Path $Destination 'package'
Expand-Archive (Join-Path $Destination $package) $packageDir
foreach ($name in 'vcnsvcom.inf', 'vcnsvcom.dll', 'vcnsvcom.cat') {
    if (-not (Test-Path (Join-Path $packageDir $name))) { throw "$package has no $name." }
}

# Windows checks the catalog when it installs the driver.
$signature = Get-AuthenticodeSignature (Join-Path $packageDir 'vcnsvcom.cat')
if ($selfSigned) {
    $expected = (Get-PfxCertificate -FilePath (Join-Path $Destination $certificate)).Thumbprint
    if ($signature.SignerCertificate.Thumbprint -ne $expected) { throw "vcnsvcom.cat isn't signed with the release's $certificate." }
}
elseif ($signature.Status -ne 'Valid') {
    throw "vcnsvcom.cat's signature isn't valid: $($signature.StatusMessage)"
}

Write-Host "virtual-com $tag driver package, signed by $($signature.SignerCertificate.Subject): $packageDir"
if ($env:GITHUB_OUTPUT) {
    @(
        "dir=$Destination"
        "package-dir=$packageDir/" # The project appends the file names to it.
        "driver-version=$version"
        "self-signed=$($selfSigned.ToString().ToLowerInvariant())"
    ) | Add-Content $env:GITHUB_OUTPUT
}
