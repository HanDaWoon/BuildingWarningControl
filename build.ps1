param([string]$GamePath = "${env:ProgramFiles(x86)}\Steam\steamapps\common\Cities Skylines II")
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GamePath 'Cities2_Data\Managed'
$output = Join-Path $PSScriptRoot 'dist\BuildingWarningControl'
$assemblies = 'mscorlib','System','System.Core','netstandard','Game','Unity.Entities','Unity.Collections',
    'Unity.Mathematics','UnityEngine.CoreModule','Colossal.Core','Colossal.Collections','Colossal.Mathematics'
Add-Type -Path "$PSHOME/Microsoft.CodeAnalysis.dll"
Add-Type -Path "$PSHOME/Microsoft.CodeAnalysis.CSharp.dll"
$references = [Microsoft.CodeAnalysis.MetadataReference[]] @(foreach ($name in $assemblies) {
    [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile((Join-Path $managed "$name.dll"))
})
$sources = [Microsoft.CodeAnalysis.SyntaxTree[]] @(foreach ($file in Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File | Sort-Object Name) {
    [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($file.FullName))
})
$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary)
$build = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('BuildingWarningControl', $sources, $references,
    $options.WithDeterministic($true).WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release))
$stream = [IO.MemoryStream]::new()
try {
    $result = $build.Emit($stream)
    if (!$result.Success) { throw ($result.Diagnostics -join [Environment]::NewLine) }
    New-Item -ItemType Directory -Path $output -Force | Out-Null
    $dll = Join-Path $output 'BuildingWarningControl.dll'
    [IO.File]::WriteAllBytes($dll, $stream.ToArray())
    Write-Output $dll
} finally { $stream.Dispose() }
