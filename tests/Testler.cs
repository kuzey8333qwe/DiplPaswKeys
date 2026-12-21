using System;
using System.Data.SqlClient;
using System.Reflection;
using DiplPaswKeys.CLS;
using DiplPaswKeys.MYMODELS;

// Çalıştırmak için: powershell -ExecutionPolicy Bypass -File tests\calistir.ps1
// Uçtan uca testler LocalDB'de geçici bir veritabanı açar ve sonunda siler.
internal static class Testler
{
    private static int gecen, kalan;

    private static void Bekle(bool kosul, string ad)
    {
        if (kosul) gecen++;
        else { kalan++; Console.WriteLine("KALDI: " + ad); }
    }

    private static int Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        HakkimdaTestleri();
        HashTestleri();
        GirisTestleri();
        Console.WriteLine(gecen + " geçti, " + kalan + " kaldı");
        return kalan == 0 ? 0 : 1;
    }

    // Hakkımda penceresinde kişisel numara durmasın
    private static void HakkimdaTestleri()
    {
        string kaynak = System.IO.File.ReadAllText("Anaform.cs");
        Bekle(!System.Text.RegularExpressions.Regex.IsMatch(kaynak, @"\d{9}"), "Hakkımda'da öğrenci numarası yok");
        Bekle(kaynak.Contains("Kuzey Ata Kılıç · Bilgisayar Programcılığı"), "Hakkımda metni");
    }

    private static void HashTestleri()
    {
        string kayit = ParolaHash.Olustur("Şifre123!");
        Bekle(ParolaHash.HashMi(kayit), "kayıt hash biçiminde");
        Bekle(!kayit.Contains("Şifre123!"), "şifre kayıtta görünmüyor");
        Bekle(kayit.Length <= 200, "kayıt sütuna sığıyor");
        Bekle(ParolaHash.Dogrula("Şifre123!", kayit), "doğru şifre");
        Bekle(ParolaHash.Dogrula("Şifre123!", kayit + "   "), "nchar dolgusu");
        Bekle(!ParolaHash.Dogrula("şifre123!", kayit), "büyük/küçük harf farkı");
        Bekle(!ParolaHash.Dogrula("", kayit), "boş şifre");
        Bekle(!ParolaHash.Dogrula(null, kayit), "null şifre");
        Bekle(!ParolaHash.Dogrula(kayit, kayit), "hash metni şifre yerine geçmiyor");
        Bekle(ParolaHash.Olustur("Şifre123!") != kayit, "aynı şifre farklı tuz");

        // Python hashlib.pbkdf2_hmac ile ayrıca üretilmiş referans (1000 tekrar)
        const string referans = "PBKDF2-SHA256$1000$c2FsdHNhbHRzYWx0c2FsdA==$vJPmKnnDDoXaOImQOTFAGJzQFYbuzej3a7cox8QIXX0=";
        Bekle(ParolaHash.Dogrula("Şifre123!", referans), "referans vektör");

        string[] bozuklar =
        {
            null, "", "düz metin", "PBKDF2-SHA256$", "PBKDF2-SHA256$abc$AA==$AA==",
            "PBKDF2-SHA256$0$c2FsdHNhbHRzYWx0c2FsdA==$vJPmKnnDDoXaOImQOTFAGJzQFYbuzej3a7cox8QIXX0=",
            "PBKDF2-SHA256$2000000000$c2FsdHNhbHRzYWx0c2FsdA==$vJPmKnnDDoXaOImQOTFAGJzQFYbuzej3a7cox8QIXX0=",
            "PBKDF2-SHA256$1000$bozuk!!$bozuk!!",
            "PBKDF2-SHA256$1000$c2FsdHNhbHRzYWx0c2FsdA==$",      // boş hash
            "PBKDF2-SHA256$1000$c2FsdHNhbHRzYWx0c2FsdA==$vJPm"   // kısaltılmış hash
        };
        foreach (string bozuk in bozuklar)
            Bekle(!ParolaHash.Dogrula("Şifre123!", bozuk), "bozuk kayıt: " + bozuk);
    }

    private static void GirisTestleri()
    {
        const string sunucu = @"Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;";
        string db = "DiplPaswKeys_Test_" + Guid.NewGuid().ToString("N");

        Calistir(sunucu, "CREATE DATABASE " + db);
        try
        {
            string baglanti = sunucu + "Database=" + db + ";Pooling=False;";
            // Uygulamanın bağlantı dizesi henüz koda gömülü (5. adımda App.config'e taşınacak)
            typeof(SQLConnectionClass)
                .GetField("SQLConnectionString", BindingFlags.NonPublic | BindingFlags.Static)
                .SetValue(null, baglanti);
            SQLConnectionClass.Baglanti();

            // Bilerek dar sütun: eski kurulumu taklit eder
            Calistir(baglanti, "CREATE TABLE KULLANICILAR (kul_kod NVARCHAR(20), kul_ad NVARCHAR(50), kul_pw NVARCHAR(50) NOT NULL)");
            Calistir(baglanti, "INSERT INTO KULLANICILAR VALUES (N'kuzey', N'Kuzey', N'eskiSifre'), (N'bos', N'Boş', N'')");

            Console.WriteLine("(Aşağıdaki 'truncated' SQL hatası beklenen: dar sütun deneniyor.)");
            Bekle(Giris.Dene("kuzey", "eskiSifre") == "Kuzey", "dar sütunda giriş yine çalışıyor");
            Bekle(Sifre(baglanti) == "eskiSifre", "dar sütunda eski şifre bozulmuyor");

            // Geçiş betiği
            Calistir(baglanti, System.IO.File.ReadAllText(@"sql\02-kul_pw-genislet.sql"));

            Bekle(Giris.Dene("kuzey", "yanlis") == null, "yanlış şifre (düz metin kayıt)");
            Bekle(Giris.Dene("kuzey", "ESKISIFRE") == null, "harf farkı (düz metin kayıt)");
            Bekle(Sifre(baglanti) == "eskiSifre", "yanlış giriş kaydı değiştirmiyor");

            Bekle(Giris.Dene("kuzey", "eskiSifre") == "Kuzey", "ilk doğru giriş");
            string hash = Sifre(baglanti);
            Bekle(ParolaHash.HashMi(hash), "ilk girişte hash'e çevrildi");

            Bekle(Giris.Dene("kuzey", "eskiSifre") == "Kuzey", "hash ile giriş");
            Bekle(Sifre(baglanti) == hash, "sonraki girişte hash değişmiyor");
            Bekle(Giris.Dene("kuzey", "yanlis") == null, "yanlış şifre (hash kayıt)");
            Bekle(Giris.Dene("kuzey", hash) == null, "hash'i yazarak girilemiyor");
            Bekle(Giris.Dene("yok", "eskiSifre") == null, "olmayan kullanıcı");
            Bekle(Giris.Dene("' OR '1'='1", "eskiSifre") == null, "SQL injection denemesi");
            Bekle(Giris.Dene("bos", "") == null, "boş şifreli kayıtla girilemiyor");

            KayitTestleri(baglanti);
        }
        finally
        {
            SqlConnection.ClearAllPools();
            Calistir(sunucu, "ALTER DATABASE " + db + " SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE " + db);
        }
    }

    private static void KayitTestleri(string baglanti)
    {
        Calistir(baglanti, "CREATE TABLE SIFRELER (sif_RECno INT IDENTITY(1,1), sif_site_adi NVARCHAR(10), sif_site_url NVARCHAR(100), "
            + "sif_kul_adi_mail NVARCHAR(100), sif_kul_sifre NVARCHAR(100), sif_notlar NVARCHAR(200), sif_kayit_tarih DATETIME, sif_guncelleme_tarih DATETIME)");

        Bekle(SIFRELER.SIFRE_Kaydet(new SIFRELER.SIFRE { sif_site_adi = "banka" }) == 1, "ilk kayıt 1 numara");
        Bekle(SIFRELER.SIFRE_Kaydet(new SIFRELER.SIFRE { sif_site_adi = "eposta" }) == 2, "yeni kayıt kendi numarasını döndürüyor");

        Bekle(SIFRELER.SIFRE_Kaydet(new SIFRELER.SIFRE { sif_RECno = 2, sif_site_adi = "okul" }) == 2, "güncelleme");
        Bekle(SIFRELER.SIFRE_Kaydet(new SIFRELER.SIFRE { sif_RECno = 99, sif_site_adi = "yok" }) == 0, "olmayan kayıt güncellenmiş sayılmıyor");

        // Sütuna sığmayan değer: hata yutulmamalı
        bool hata = false;
        try { SIFRELER.SIFRE_Kaydet(new SIFRELER.SIFRE { sif_site_adi = "cok uzun bir site adi" }); }
        catch (SqlException) { hata = true; }
        Bekle(hata, "başarısız ekleme hata fırlatıyor");

        hata = false;
        try { SIFRELER.SIFRE_Kaydet(new SIFRELER.SIFRE { sif_RECno = 1, sif_site_adi = "cok uzun bir site adi" }); }
        catch (SqlException) { hata = true; }
        Bekle(hata, "başarısız güncelleme hata fırlatıyor");

        Bekle(!SIFRELER.SIFRE_Sil(99), "olmayan kayıt silinmiş sayılmıyor");
        Bekle(SIFRELER.SIFRE_Sil(2), "silme");
    }

    private static void Calistir(string baglanti, string sorgu)
    {
        using (var con = new SqlConnection(baglanti))
        using (var com = new SqlCommand(sorgu, con))
        {
            con.Open();
            com.ExecuteNonQuery();
        }
    }

    private static string Sifre(string baglanti)
    {
        using (var con = new SqlConnection(baglanti))
        using (var com = new SqlCommand("SELECT kul_pw FROM KULLANICILAR WHERE kul_kod = N'kuzey'", con))
        {
            con.Open();
            return (string)com.ExecuteScalar();
        }
    }
}
