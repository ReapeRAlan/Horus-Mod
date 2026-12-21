[CmdletBinding()]
param([string]$Destination = (Join-Path $PSScriptRoot 'dist'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$dll = Get-Item -LiteralPath (Join-Path $PSScriptRoot 'bin\Release\net472\HorusMod.dll')
$build = $dll.VersionInfo.ProductVersion
$manifestPath = Join-Path $PSScriptRoot 'nomnom_manifest.json'
$metadata = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$artifact = $metadata.artifacts[0]
$name = 'Horus-' + $build.Replace('+','-') + '.zip'
if ($metadata.autoUpdateArtifacts -or $metadata.artifacts.Count -ne 1 -or
    $artifact.version -ne $build.Split('+')[0] -or $dll.VersionInfo.FileVersion -ne "$($artifact.version).0" -or
    $artifact.artifactUrl -cne "./$name" -or
    $name -cnotmatch '^Horus-[0-9]+\.[0-9]+\.[0-9]+-local\.[0-9]+\.zip$') {
    throw 'Build and local package manifest disagree. Check the Release DLL and nomnom_manifest.json.'
}
$dir = [IO.Directory]::CreateDirectory($Destination).FullName
$plugin = 'BepInEx/plugins/HorusMod/'
$hash = (Get-FileHash -LiteralPath $dll.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
$archive = Join-Path $dir $name
$stream = [IO.File]::Open($archive, [IO.FileMode]::Create, [IO.FileAccess]::Write)
try {
    $zip = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Create)
    try {
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $dll.FullName, $plugin + 'HorusMod.dll')
        $writer = [IO.StreamWriter]::new($zip.CreateEntry($plugin + 'SHA256SUMS.txt').Open(), [Text.Encoding]::ASCII)
        try { $writer.WriteLine("$hash  HorusMod.dll") } finally { $writer.Dispose() }
        foreach ($relative in 'README.md','LICENSE','CHANGELOG.md','nomnom_manifest.json',
                 'docs/validation-1.4.4.md') {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Join-Path $PSScriptRoot $relative), $relative)
        }
    } finally { $zip.Dispose() }
} finally { $stream.Dispose() }
Copy-Item -LiteralPath $manifestPath -Destination $dir -Force
[ordered]@{
    id = $metadata.id
    version = $artifact.version
    build = $build
    channel = 'local'
    archive = $name
    archiveSha256 = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
    plugin = $plugin + 'HorusMod.dll'
    pluginSha256 = $hash
} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $dir 'release-manifest.json') -Encoding UTF8
Write-Output "Packaged $name ($hash)"
