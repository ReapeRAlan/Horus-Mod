[CmdletBinding()]
param(
    [string]$Destination = (Join-Path $PSScriptRoot 'dist'),
    [string]$Trailer
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem

$version = '1.5.0-beta.1'
$numericVersion = '1.5.0.0'
$name = "Horus_Mod_Director_v$version.zip"
$url = "https://github.com/ReapeRAlan/Horus-Mod/releases/download/v$version/$name"
$plugin = 'BepInEx/plugins/HorusMod/'
$utf8 = [Text.UTF8Encoding]::new($false, $true)
$dll = Get-Item -LiteralPath (Join-Path $PSScriptRoot 'bin/Release/net472/HorusMod.dll')
$build = $dll.VersionInfo.ProductVersion
$assembly = [Reflection.AssemblyName]::GetAssemblyName($dll.FullName)
$manifestPath = Join-Path $PSScriptRoot 'nomnom_manifest.json'
$metadata = [IO.File]::ReadAllText($manifestPath, $utf8) | ConvertFrom-Json
$artifact = $metadata.artifacts[0]
if ($metadata.id -cne 'HorusMod' -or $metadata.displayName -cne 'Horus Mod Director' -or
    $metadata.autoUpdateArtifacts -isnot [bool] -or $metadata.autoUpdateArtifacts -or
    $metadata.artifacts.Count -ne 1 -or $artifact.version -cne $version -or $artifact.artifactUrl -cne $url -or
    $build -cne $version -or $dll.VersionInfo.FileVersion -ne $numericVersion -or
    $assembly.Name -cne 'HorusMod' -or $assembly.Version.ToString() -ne $numericVersion) {
    throw 'Build and package manifest disagree. Check the Release DLL and nomnom_manifest.json.'
}

$source = git -C $PSScriptRoot rev-parse --verify HEAD
if ($LASTEXITCODE -or $source -notmatch '^[0-9a-f]{40}$') { throw 'A source commit is required for the review manifest.' }
$changes = git -C $PSScriptRoot status --porcelain
if ($LASTEXITCODE -or $changes) { throw 'Package the reviewed source from a clean checkout.' }

# Explicit allowlist. Normalize checkout line endings and ZIP timestamps for repeatable packaging.
$documents = 'README.md', 'LICENSE', 'CHANGELOG.md', 'nomnom_manifest.json',
             'docs/director-preview.md', "docs/validation-$version.md", "docs/release-notes-$version.md"
git -C $PSScriptRoot ls-files --error-unmatch -- @documents | Out-Null
if ($LASTEXITCODE) { throw 'Every package document must belong to the reviewed source.' }

function Get-ReleaseDigest([byte[]]$Bytes) {
    $algorithm = [Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($algorithm.ComputeHash($Bytes)).Replace('-', '').ToLowerInvariant() }
    finally { $algorithm.Dispose() }
}

$entries = [ordered]@{}
$entries[$plugin + 'HorusMod.dll'] = [IO.File]::ReadAllBytes($dll.FullName)
$hash = Get-ReleaseDigest $entries[$plugin + 'HorusMod.dll']
$entries[$plugin + 'SHA256SUMS.txt'] = $utf8.GetBytes("$hash  HorusMod.dll`n")
foreach ($relative in $documents) {
    $text = [IO.File]::ReadAllText((Join-Path $PSScriptRoot $relative), $utf8)
    $entries[$relative] = $utf8.GetBytes($text.Replace("`r`n", "`n"))
}

$dir = [IO.Directory]::CreateDirectory($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)).FullName
$assets = $name, 'nomnom_manifest.json', 'release-manifest.json'
if ($Trailer) {
    $video = Get-Item -LiteralPath $Trailer
    if ($video.PSIsContainer -or $video.Name -cne 'Horus-Director-1.5-Trailer.mp4') {
        throw 'Use the reviewed Director trailer.'
    }
    $assets += $video.Name
}
foreach ($asset in ($assets + 'SHA256SUMS.txt')) {
    if (Test-Path -LiteralPath (Join-Path $dir $asset)) { throw 'Choose a fresh destination to preserve existing release assets.' }
}

$archive = Join-Path $dir $name
$stream = [IO.File]::Open($archive, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write)
try {
    $zip = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($path in $entries.Keys) {
            $entry = $zip.CreateEntry($path, [IO.Compression.CompressionLevel]::Optimal)
            $entry.LastWriteTime = [DateTimeOffset]::new(1980, 1, 1, 0, 0, 0, [TimeSpan]::Zero)
            $data = $entries[$path]
            $output = $entry.Open()
            try { $output.Write($data, 0, $data.Length) } finally { $output.Dispose() }
        }
    } finally { $zip.Dispose() }
} finally { $stream.Dispose() }

[IO.File]::WriteAllBytes((Join-Path $dir 'nomnom_manifest.json'), $entries['nomnom_manifest.json'])
$manifest = [ordered]@{
    id = $metadata.id
    version = $version
    build = $build
    channel = 'prerelease'
    prerelease = $true
    sourceCommit = $source
    proposedTag = "v$version"
    archive = $name
    archiveSha256 = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
    plugin = $plugin + 'HorusMod.dll'
    pluginSha256 = $hash
} | ConvertTo-Json
[IO.File]::WriteAllText((Join-Path $dir 'release-manifest.json'), $manifest.Replace("`r`n", "`n") + "`n", $utf8)
if ($Trailer) {
    [IO.File]::Copy($video.FullName, (Join-Path $dir $video.Name), $false)
}
$checksums = foreach ($asset in $assets) {
    $digest = (Get-FileHash -LiteralPath (Join-Path $dir $asset) -Algorithm SHA256).Hash.ToLowerInvariant()
    "$digest  $asset"
}
[IO.File]::WriteAllText((Join-Path $dir 'SHA256SUMS.txt'), ($checksums -join "`n") + "`n", $utf8)
Write-Output "Packaged prerelease $name at $source ($hash)"
