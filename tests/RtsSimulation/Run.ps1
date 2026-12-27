# Replay mission transitions without referencing a game installation.
# Use the actual site creation, lifecycle, exit search, timers, charges and
# persistence. The engine's terrain and native spawns are replaced by Stubs.cs.
param([switch]$NoRestore)
$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../src/Economy/RtsFactoryManager.cs'))
function Get-FactorySourceSection([string]$Start, [string]$End) {
    $first = $source.IndexOf($Start, [StringComparison]::Ordinal)
    if ($first -lt 0) { throw "Factory test needs review. Missing $Start" }
    $last = $source.IndexOf($End, $first, [StringComparison]::Ordinal)
    if ($last -lt 0) { throw "Factory test needs review. Missing $End" }
    return $source.Substring($first, $last - $first)
}
$code = Get-FactorySourceSection 'using System;' 'using Mirage;'
$code += "using HorusMod.Networking;`nusing HorusMod.Logging;`nusing HorusMod.UI;`n"
$code += Get-FactorySourceSection 'namespace HorusMod.Economy' '        public UnitDefinition ResolveVisualBuildingDefinition('
$code += Get-FactorySourceSection '        private Vector3? GetFactoryGroundSpawnPosition(' '        private float GetFactoryGroundHeight('
$code += Get-FactorySourceSection '        private bool TryBuildValidatedGroundSpawn(' '        private bool TrySampleFactoryTerrainHeight('
$code += Get-FactorySourceSection '        private RtsFactory CreateRuntimeFactory(' '        private void LogPermissionBlocked('
$code += Get-FactorySourceSection '        public bool CanUseFactoryFaction(' '        private void ReportFactoryRejected('
$code += Get-FactorySourceSection '        public RtsFactory CreateFactoryAtPlacement(' '        public RtsFactory CreateFactoryFromUnit('
$code += Get-FactorySourceSection '        public void RemoveProductionQueueItem(' '        public void SetRallyPoint('
$tail = $source.IndexOf('        private static RtsFactoriesConfig Defaults()', [StringComparison]::Ordinal)
if ($tail -lt 0 -or !$code.Contains('void ProcessFactoryProduction(')) { throw 'Factory test needs review.' }
$code += $source.Substring($tail)
$code = $code.Replace('public class RtsFactoryManager', 'public partial class RtsFactoryManager')
$target = [IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'obj')).FullName
[IO.File]::WriteAllText((Join-Path $target 'FactorySimulation.g.cs'), $code)
$runArguments = @('run', '--project', (Join-Path $PSScriptRoot 'RtsSimulation.csproj'), '-c', 'Release')
if ($NoRestore) { $runArguments += '--no-restore' }
dotnet @runArguments
if ($LASTEXITCODE) { throw 'RTS simulation failed.' }
