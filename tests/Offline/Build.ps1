# These probes are for an isolated player copy only. This script builds without deploying.
param(
    [Parameter(Mandatory = $true)][string]$GameDir,
    [string]$Plugin = (Join-Path $PSScriptRoot '..\..\bin\Release\net472\HorusMod.dll')
)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:DOTNET_ROOT "sdk\$(dotnet --version)\Roslyn\bincore\csc.dll"
$managed = Join-Path $GameDir 'NuclearOption_Data\Managed'
$refs = 'mscorlib','netstandard','System','System.Core','Assembly-CSharp','UnityEngine',
    'UnityEngine.CoreModule','UnityEngine.PhysicsModule','UnityEngine.InputLegacyModule','Rewired_Core','Mirage','UniTask','com.rlabrecque.steamworks.net' |
    ForEach-Object { "/r:$managed\$_.dll" }
$refs += "/r:$GameDir\BepInEx\core\BepInEx.dll", "/r:$GameDir\BepInEx\core\0Harmony.dll"
$refs += "/r:$Plugin"
$destination = [IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'bin')).FullName
foreach ($name in 'HorusFocusProbe','HorusAnchorProbe','HorusShortcutProbe','HorusAircraftProbe') {
    & dotnet $compiler /nologo /t:library /nostdlib+ @refs "/out:$destination\$name.dll" "$PSScriptRoot\$name.cs"
    if ($LASTEXITCODE -ne 0) { throw "Probe build failed for $name" }
}
