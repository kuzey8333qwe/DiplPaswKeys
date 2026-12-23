# Testleri derleyip calistirir. Visual Studio (C# derleyicisi) ve SQL Server LocalDB ister.
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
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

$gruplar = @(& $exe --gruplar | ForEach-Object { $_.Trim([char]0xFEFF, ' ') })
if ($LASTEXITCODE -ne 0 -or $gruplar.Count -eq 0) { throw 'test gruplari okunamadi' }

# LocalDB bastan acilsin: gruplar ayni anda uyandirmaya calismasin
if (Get-Command sqllocaldb -ErrorAction SilentlyContinue) { sqllocaldb start MSSQLLocalDB | Out-Null }

$enFazla = 4
$tekBasina = 'zamanlama'   # sure olcer: yaninda baska surec calismamali
$gecen = 0
$kalan = 0
$dusenler = @()

function Baslat($grup) {
    $bilgi = New-Object System.Diagnostics.ProcessStartInfo $exe, $grup
    $bilgi.UseShellExecute = $false
    $bilgi.RedirectStandardOutput = $true
    $bilgi.RedirectStandardError = $true
    $bilgi.StandardOutputEncoding = [System.Text.Encoding]::UTF8
    $bilgi.StandardErrorEncoding = [System.Text.Encoding]::UTF8
    $bilgi.WorkingDirectory = (Get-Location).Path
    $surec = [System.Diagnostics.Process]::Start($bilgi)
    @{ Ad = $grup; Surec = $surec; Cikti = $surec.StandardOutput.ReadToEndAsync()
       Hata = $surec.StandardError.ReadToEndAsync(); Sure = [System.Diagnostics.Stopwatch]::StartNew() }
}

# Grubun tum ciktisini yazar; ozet satiri yoksa (coktu, takildi) ya da cikis kodu 0 degilse grup dusmustur.
function Bitir($is) {
    $is.Surec.WaitForExit()
    $cikti = $is.Cikti.Result + $is.Hata.Result
    Write-Host ("== {0} ({1:N0} sn, cikis {2})" -f $is.Ad, $is.Sure.Elapsed.TotalSeconds, $is.Surec.ExitCode)
    Write-Host $cikti.TrimEnd()
    $ozet = [regex]::Match($cikti, '(?m)^(\d+) ge\S+, (\d+) kald')
    if ($ozet.Success) {
        $script:gecen += [int]$ozet.Groups[1].Value
        $script:kalan += [int]$ozet.Groups[2].Value
    }
    if (-not $ozet.Success -or $is.Surec.ExitCode -ne 0) { $script:dusenler += $is.Ad }
}

function Calistir($adlar, $ayniAnda) {
    $sira = New-Object System.Collections.Queue
    foreach ($ad in $adlar) { $sira.Enqueue($ad) }
    $calisan = @()
    while ($sira.Count -gt 0 -or $calisan.Count -gt 0) {
        while ($sira.Count -gt 0 -and $calisan.Count -lt $ayniAnda) { $calisan += Baslat $sira.Dequeue() }
        Start-Sleep -Milliseconds 200
        $suren = @()
        foreach ($is in $calisan) {
            if (-not $is.Surec.HasExited -and $is.Sure.Elapsed.TotalMinutes -gt 10) { $is.Surec.Kill() }
            if ($is.Surec.HasExited) { Bitir $is } else { $suren += $is }
        }
        $calisan = $suren
    }
}

$toplamSure = [System.Diagnostics.Stopwatch]::StartNew()
Calistir @($gruplar | Where-Object { $_ -ne $tekBasina }) $enFazla
Calistir @($gruplar | Where-Object { $_ -eq $tekBasina }) 1

Write-Host ("TOPLAM: {0} gecti, {1} kaldi ({2:N0} sn)" -f $gecen, $kalan, $toplamSure.Elapsed.TotalSeconds)
if ($dusenler.Count -gt 0) { Write-Host ('DUSEN GRUPLAR: ' + ($dusenler -join ', ')) }
if ($kalan -gt 0 -or $dusenler.Count -gt 0) { exit 1 }
exit 0
