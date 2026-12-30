# Run in a clean checkout after building both native projects.
param(
    [Parameter(Mandatory)][ValidateSet('Debug', 'Release')][string]$Configuration,
    [Parameter(Mandatory)][ValidateSet('framework-dependent', 'self-contained', 'both')][string]$Package,
    [Parameter(Mandatory)][string]$OutputDirectory
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$version = & "$PSScriptRoot/Get-Version.ps1"
$profile = $Configuration.ToLowerInvariant()
$dll = "$root/ssh-rust/target/$profile/ssh_rust.dll"
$updater = "$root/updater/target/$profile/updater.exe"
foreach ($file in $dll, $updater) {
    if (!(Get-Item -LiteralPath $file).Length) { throw "Missing or empty native binary: $file" }
}

# The publish profiles bundle native libraries for self-extraction. Check the
# actual DLL bytes, not just a filename string in the application's metadata.
Add-Type -TypeDefinition @'
using System;
using System.IO;
public static class RemoteXBundle {
    public static bool ContainsFile(string exe, string dll) =>
        File.ReadAllBytes(exe).AsSpan().IndexOf(File.ReadAllBytes(dll)) >= 0;
}
'@
$handle = [Runtime.InteropServices.NativeLibrary]::Load($dll)
try {
    $null = [Runtime.InteropServices.NativeLibrary]::GetExport($handle, 'sr_connect')
} finally {
    [Runtime.InteropServices.NativeLibrary]::Free($handle)
}

$prefix = "RemoteX-$version"
if ($Configuration -eq 'Debug') { $prefix += '-Debug' }
foreach ($kind in 'framework-dependent', 'self-contained') {
    if ($Package -ne 'both' -and $Package -ne $kind) { continue }
    $suffix = if ($kind -eq 'self-contained') { '-self-contained' } else { '' }
    $name = "$prefix-net10-x64$suffix"
    $stage = Join-Path $OutputDirectory $name
    if ((Test-Path -LiteralPath $stage) -or (Test-Path -LiteralPath "$stage.zip")) {
        throw "Package output already exists: $name"
    }
    dotnet publish "$root/Ui/Ui.csproj" -c $Configuration "-p:PublishProfile=x64-net10$suffix" -o $stage -m:1 -nr:false
    if ($LASTEXITCODE) { throw "Publish failed for $name" }
    $exe = (Get-Item -LiteralPath "$stage/RemoteX.exe").FullName
    if (![RemoteXBundle]::ContainsFile($exe, $dll)) { throw "Unexpected or missing embedded ssh_rust.dll in $name" }
    Copy-Item -LiteralPath $updater -Destination $stage
    & "$PSScriptRoot/Compress-Release.ps1" -PublishDirectory $stage
    $archive = [IO.Compression.ZipFile]::OpenRead((Get-Item -LiteralPath "$stage.zip").FullName)
    try {
        # Only the two standalone executables belong in the single-file distributions.
        if ($archive.Entries.Count -ne 2 -or !$archive.GetEntry('RemoteX.exe').Length -or
            !$archive.GetEntry('updater.exe').Length) { throw "Unexpected ZIP contents in $name" }
    } finally {
        $archive.Dispose()
    }
    Write-Host "Verified $name.zip"
}
