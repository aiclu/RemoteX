param(
    [Parameter(Mandatory)]
    [string]$PublishDirectory
)

$ErrorActionPreference = 'Stop'
$source = Get-Item -LiteralPath $PublishDirectory
if (-not $source.PSIsContainer) {
    throw "Expected a publish directory: $PublishDirectory"
}

$destination = "$($source.FullName).zip"
$temporaryArchive = "$destination.$([Guid]::NewGuid().ToString('N')).tmp"
try {
    $archive = [IO.Compression.ZipFile]::Open($temporaryArchive, [IO.Compression.ZipArchiveMode]::Create)
    try {
        $files = Get-ChildItem -LiteralPath $source.FullName -File -Recurse -Force |
            Where-Object { $_.Extension -ne '.pdb' }
        foreach ($file in $files) {
            $entryName = [IO.Path]::GetRelativePath($source.FullName, $file.FullName).Replace('\', '/')
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $archive, $file.FullName, $entryName, [IO.Compression.CompressionLevel]::Optimal)
        }
    }
    finally {
        $archive.Dispose()
    }

    [IO.File]::Move($temporaryArchive, $destination, $true)
}
finally {
    [IO.File]::Delete($temporaryArchive)
}
