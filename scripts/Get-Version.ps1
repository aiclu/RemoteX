param(
    [string]$ExpectedTag,
    [string]$VersionFile = "$PSScriptRoot/../Ui/AppVersion.cs"
)

$ErrorActionPreference = 'Stop'
$source = Get-Content -LiteralPath $VersionFile -Raw
$numbers = foreach ($name in 'Major', 'Minor', 'Patch', 'Build') {
    if ($source -cnotmatch "public const uint $name = (\d+);") { throw "Missing version field $name" }
    [uint32]$Matches[1]
}
if ($source -cnotmatch 'public const string PreRelease = "([0-9A-Za-z.-]*)";') {
    throw 'Missing or invalid PreRelease'
}
$preRelease = $Matches[1]
# Match Shawn.Utils.VersionHelper.Version.ToString(), including zero-build previews.
$version = $numbers[0..2] -join '.'
if ($numbers[3]) { $version += ".$($numbers[3])" }
if ($preRelease) { $version += "-$preRelease" }
if ($PSBoundParameters.ContainsKey('ExpectedTag') -and $ExpectedTag -cne "v$version") {
    throw "Expected tag v$version for this source revision"
}
if ($env:GITHUB_ENV) {
    "BuildVersion=$version" >> $env:GITHUB_ENV
    "PreRelease=$preRelease" >> $env:GITHUB_ENV
}
$version
