# Testleri derleyip calistirir. Visual Studio (C# derleyicisi) ve SQL Server LocalDB ister.
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)

$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$csc = & $vswhere -latest -products * -find 'MSBuild\**\Bin\Roslyn\csc.exe' | Select-Object -First 1
if (-not $csc) { throw 'csc.exe bulunamadi' }

$exe = Join-Path $env:TEMP 'DiplPaswKeys.Testler.exe'
& $csc /nologo /utf8output /codepage:65001 "/out:$exe" CLS\ParolaHash.cs CLS\Giris.cs CLS\SQLConnectionClass.cs MYMODELS\SIFRELER.cs tests\Testler.cs
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

& $exe
exit $LASTEXITCODE
