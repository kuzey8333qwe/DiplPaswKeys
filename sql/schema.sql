-- Sıfırdan kurulum: veritabanını ve iki tabloyu oluşturur. SSMS'te bir kez çalıştır.
-- Birden çok kez çalıştırılabilir; var olan tabloya ve veriye dokunmaz.
-- Eski bir veritabanın varsa bunu değil, sırayla 02 ve 03 betiklerini çalıştır.
-- Veritabanı adını değiştirirsen App.config'deki bağlantı dizesini de değiştir.
IF DB_ID(N'Dipp_pass_keys') IS NULL
    CREATE DATABASE Dipp_pass_keys;
GO
USE Dipp_pass_keys;
GO
IF OBJECT_ID(N'dbo.KULLANICILAR', N'U') IS NULL
    CREATE TABLE dbo.KULLANICILAR (
        kul_kod     NVARCHAR(50)  NOT NULL PRIMARY KEY, -- girişte yazılan kod
        kul_ad      NVARCHAR(100) NOT NULL,             -- ekranda görünen ad
        kul_pw      NVARCHAR(200) NOT NULL,             -- PBKDF2 hash'i (ilk girişte hash'e döner)
        kul_anahtar NVARCHAR(400) NULL                  -- giriş şifresiyle sarılmış veri anahtarı
    );
GO
IF OBJECT_ID(N'dbo.SIFRELER', N'U') IS NULL
    CREATE TABLE dbo.SIFRELER (
        sif_RECno            INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        sif_site_adi         NVARCHAR(200) NULL,
        sif_site_url         NVARCHAR(500) NULL,
        sif_kul_adi_mail     NVARCHAR(200) NULL,
        sif_kul_sifre        NVARCHAR(MAX) NULL,        -- AES ile şifreli
        sif_notlar           NVARCHAR(MAX) NULL,        -- AES ile şifreli
        sif_kayit_tarih      DATETIME NULL,
        sif_guncelleme_tarih DATETIME NULL,
        sif_kul_kod          NVARCHAR(50) NULL          -- kaydın sahibi
            REFERENCES dbo.KULLANICILAR (kul_kod)
    );
GO
