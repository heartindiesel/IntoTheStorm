param([switch]$Test)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw 'Windows .NET Framework 4.x compiler not found.' }
$output = Join-Path $PSScriptRoot 'Portable'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$sources = @('Telemetry.cs', 'PlatformView.cs', 'Program.cs') | ForEach-Object { Join-Path $PSScriptRoot $_ }
& $compiler /nologo /target:winexe /platform:x64 /optimize+ /utf8output "/out:$output/2DOFSimulator.exe" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll $sources
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'README.md') -Destination (Join-Path $output 'README.md')
Compress-Archive -LiteralPath $output -DestinationPath (Join-Path $PSScriptRoot '2DOFSimulator-Portable.zip') -Force
if ($Test) {
    $testOutput = Join-Path $PSScriptRoot 'TestOutput'
    New-Item -ItemType Directory -Path $testOutput -Force | Out-Null
    & $compiler /nologo /target:exe /main:SimulatorTests /platform:x64 /optimize+ /utf8output "/out:$testOutput/SimulatorTests.exe" /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll $sources (Join-Path $PSScriptRoot 'Tests.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
    & (Join-Path $testOutput 'SimulatorTests.exe')
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
}
Write-Output "Portable executable: $output/2DOFSimulator.exe"
