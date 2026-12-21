# Testleri derleyip calistirir. Visual Studio (C# derleyicisi) ve SQL Server LocalDB ister.
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)

$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$csc = & $vswhere -latest -products * -find 'MSBuild\**\Bin\Roslyn\csc.exe' | Select-Object -First 1
if (-not $csc) { throw 'csc.exe bulunamadi' }

# Formlar da test edildigi icin .resx dosyalari .resources'a cevrilir
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$kaynaklar = foreach ($form in 'Anaform', 'Login') {
    $hedef = Join-Path $env:TEMP "DiplPaswKeys.$form.resources"
    $okuyucu = New-Object System.Resources.ResXResourceReader((Resolve-Path "$form.resx").Path)
    $yazici = New-Object System.Resources.ResourceWriter($hedef)
    foreach ($oge in $okuyucu) { $yazici.AddResource($oge.Key, $oge.Value) }
    $yazici.Close()
    $okuyucu.Close()
    "/resource:$hedef,DiplPaswKeys.$form.resources"
}

$dosyalar = 'CLS\ParolaHash.cs', 'CLS\Giris.cs', 'CLS\Kasa.cs', 'CLS\SQLConnectionClass.cs', 'CLS\Myglobals.cs', 'MYMODELS\SIFRELER.cs',
    'Anaform.cs', 'Anaform.Designer.cs', 'Login.cs', 'Login.Designer.cs', 'Properties\AssemblyInfo.cs', 'tests\Testler.cs'

$exe = Join-Path $env:TEMP 'DiplPaswKeys.Testler.exe'
& $csc /nologo /utf8output /codepage:65001 /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Configuration.dll "/out:$exe" $kaynaklar $dosyalar
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

& $exe
exit $LASTEXITCODE
