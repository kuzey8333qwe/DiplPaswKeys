-- Kayıtlar kullanıcıya bağlanıyor ve şifrelenmeye hazırlanıyor.
-- Önce veritabanının YEDEĞİNİ al. Uygulamayı yeni sürümle açmadan önce SSMS'te çalıştır (02'den sonra).
-- Birden çok kez çalıştırılabilir.
IF COL_LENGTH(N'dbo.SIFRELER', N'sif_kul_kod') IS NULL
    ALTER TABLE dbo.SIFRELER ADD sif_kul_kod NVARCHAR(50) NULL;

-- Kullanıcının, giriş şifresiyle sarılmış veri anahtarı.
IF COL_LENGTH(N'dbo.KULLANICILAR', N'kul_anahtar') IS NULL
    ALTER TABLE dbo.KULLANICILAR ADD kul_anahtar NVARCHAR(400) NULL;

-- Şifreli metin düz metinden uzundur. (COL_LENGTH -1 = zaten MAX)
IF COL_LENGTH(N'dbo.SIFRELER', N'sif_kul_sifre') <> -1
    ALTER TABLE dbo.SIFRELER ALTER COLUMN sif_kul_sifre NVARCHAR(MAX) NULL;
IF COL_LENGTH(N'dbo.SIFRELER', N'sif_notlar') <> -1
    ALTER TABLE dbo.SIFRELER ALTER COLUMN sif_notlar NVARCHAR(MAX) NULL;

-- Tek kullanıcı varsa eski kayıtlar ona atanır; birden çoksa kimin olduğu bilinemez, boş kalır.
-- EXEC içinde: aynı betikte yeni eklenen sütun ancak böyle kullanılabilir.
EXEC(N'
IF (SELECT COUNT(*) FROM dbo.KULLANICILAR) = 1
    UPDATE dbo.SIFRELER SET sif_kul_kod = (SELECT RTRIM(kul_kod) FROM dbo.KULLANICILAR)
    WHERE sif_kul_kod IS NULL;

DECLARE @sahipsiz INT = (SELECT COUNT(*) FROM dbo.SIFRELER WHERE sif_kul_kod IS NULL);
IF @sahipsiz > 0
    PRINT CONCAT(@sahipsiz, N'' kayıt sahipsiz kaldı ve uygulamada görünmeyecek. Elle atamak için: UPDATE dbo.SIFRELER SET sif_kul_kod = N''''KULLANICI_KODU'''' WHERE sif_RECno = ...'');
');
