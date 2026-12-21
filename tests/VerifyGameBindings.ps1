<#
.SYNOPSIS
Checks a built Horus plugin against a local Nuclear Option installation without starting the game.
.DESCRIPTION
Pass the DLLs actually being deployed. An added optional argument can break an old binary even
when its source still compiles. Resolve full method and field references, including ones in paths
the test mission might not take. This does not check reflection-only calls or gameplay behavior.
.EXAMPLE
./tests/VerifyGameBindings.ps1 -GameDir $game -Plugin ./bin/Release/net472/HorusMod.dll
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$GameDir,
    [Parameter(Mandatory = $true)][string[]]$Plugin,
    [string]$ManagedDir = ''
)

$ErrorActionPreference = 'Stop'
if (!$ManagedDir) { $ManagedDir = Join-Path $GameDir 'NuclearOption_Data/Managed' }
$managed = (Resolve-Path -LiteralPath $ManagedDir).Path
if (!(Test-Path -LiteralPath (Join-Path $managed 'Assembly-CSharp.dll'))) {
    throw 'Expected Assembly-CSharp.dll in the managed game directory.'
}
$cecil = (Resolve-Path -LiteralPath (Join-Path $GameDir 'BepInEx/core/Mono.Cecil.dll')).Path
$null = [Reflection.Assembly]::LoadFrom($cecil)
$resolver = New-Object Mono.Cecil.DefaultAssemblyResolver
try {
    # Do not let assemblies in the current directory mask a broken game reference.
    foreach ($dir in $resolver.GetSearchDirectories()) { $resolver.RemoveSearchDirectory($dir) }
    $resolver.AddSearchDirectory($managed)
    $parameters = New-Object Mono.Cecil.ReaderParameters
    $parameters.AssemblyResolver = $resolver
    $scope = '^(Assembly-CSharp|Mirage|Rewired_Core|UnityEngine(\..*)?)$'
    $missing = 0
    foreach ($path in $Plugin) {
        $file = (Resolve-Path -LiteralPath $path).Path
        $assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($file, $parameters)
        try {
            $module = $assembly.MainModule
            $types = @($module.GetTypeReferences() | Where-Object { $_.Scope.Name -match $scope })
            $members = @($module.GetMemberReferences() | Where-Object { $_.DeclaringType.Scope.Name -match $scope })
            if (!$members.Count) { throw "No game references in $($module.Name). Pass a client or server plugin." }
            foreach ($reference in $types + $members) {
                if ($null -eq $reference.Resolve()) {
                    Write-Warning "$($module.Name) cannot resolve $($reference.FullName)"
                    $missing++
                }
            }
            Write-Output "$($module.Name) checked $($types.Count) types and $($members.Count) members."
        }
        finally { $assembly.Dispose() }
    }
    if ($missing) { throw "Unresolved game references found ($missing)." }
}
finally { $resolver.Dispose() }
