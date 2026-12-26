$ErrorActionPreference = 'Stop'

$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'The .NET Framework C# compiler was not found. Open QueueingSimulator.csproj in Visual Studio with the .NET Framework 4.8 targeting pack.'
}

$output = Join-Path $PSScriptRoot 'QueueingSimulator.exe'
$sources = 'Program.cs', 'MainForm.cs', 'QueueEngine.cs', 'SimulationVisual.cs' |
    ForEach-Object { Join-Path $PSScriptRoot $_ }

& $compiler /nologo /target:winexe /optimize+ /codepage:65001 "/out:$output" /reference:System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll $sources
if ($LASTEXITCODE -ne 0) {
    throw "Build failed with compiler exit code $LASTEXITCODE."
}

Write-Output $output
