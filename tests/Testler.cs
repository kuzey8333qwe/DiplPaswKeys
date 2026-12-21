using System;
using System.Data.SqlClient;
using System.Reflection;
using System.Windows.Forms;
using DiplPaswKeys;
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

    [STAThread]
    private static int Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        HakkimdaTestleri();
        MarkaTestleri();
        HashTestleri();
        GirisTestleri();
        SahipAtamaTestleri();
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

    private static void MarkaTestleri()
    {
        Bekle(Myglobals.Marka == "Kuzata Yazılım", "marka adı");
        var sirket = typeof(Testler).Assembly.GetCustomAttribute<AssemblyCompanyAttribute>();
        Bekle(sirket != null && sirket.Company == Myglobals.Marka, "derleme bilgisindeki şirket adı");
        foreach (string dosya in new[] { "Anaform.cs", "Login.cs" })
            Bekle(!System.IO.File.ReadAllText(dosya).Contains("EMRE"), "eski ad kalmadı: " + dosya);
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
            GizlilikTestleri();
            SahiplikTestleri(baglanti);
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
        Calistir(baglanti, Betik03());
        Calistir(baglanti, Betik03());
        Bekle(true, "03 betiği iki kez çalışıyor");
        Myglobals.Aktif_kullanici_kodu = "kuzey"; // oturum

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

    private static T Alan<T>(object nesne, string ad)
    {
        return (T)nesne.GetType().GetField(ad, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(nesne);
    }

    private static void Cagir(object nesne, string ad, params object[] parametreler)
    {
        nesne.GetType().GetMethod(ad, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(nesne, parametreler);
    }

    // Form ekran dışında açılır. Kapatılmaz (FormClosing uygulamayı sonlandırır), yalnız Dispose edilir.
    private static Anaform AnaformAc()
    {
        var form = new Anaform { StartPosition = FormStartPosition.Manual, Location = new System.Drawing.Point(-32000, -32000), ShowInTaskbar = false };
        form.Show();
        Application.DoEvents();
        return form;
    }

    private static void SatiraTikla(Anaform form, int satir)
    {
        Cagir(form, "dataGridView1_CellClick", null, new DataGridViewCellEventArgs(0, satir));
    }

    private static void GizlilikTestleri()
    {
        using (var login = new Login())
            Bekle(Alan<TextBox>(login, "txt_şifre").UseSystemPasswordChar, "giriş şifresi gizli");

        SIFRELER.SIFRE_Kaydet(new SIFRELER.SIFRE { sif_site_adi = "ikinci", sif_kul_sifre = "abc" });
        using (Anaform form = AnaformAc())
        {
            var kutu = Alan<TextBox>(form, "txtSifre");
            var goster = Alan<CheckBox>(form, "chkSifreGoster");
            var liste = Alan<DataGridView>(form, "dataGridView1");

            Bekle(kutu.UseSystemPasswordChar, "kayıt şifresi gizli");
            Bekle(goster.Parent == kutu.Parent && goster.Left >= kutu.Right, "Göster kutusu şifrenin yanında");
            Bekle(goster.Right <= goster.Parent.ClientSize.Width, "Göster kutusu sığıyor");
            bool cakisma = false;
            foreach (Control diger in goster.Parent.Controls)
                if (diger != goster && diger.Bounds.IntersectsWith(goster.Bounds)) cakisma = true;
            Bekle(!cakisma, "Göster kutusu başka denetimle çakışmıyor");

            goster.Checked = true;
            Bekle(!kutu.UseSystemPasswordChar, "Göster açınca şifre görünüyor");
            SatiraTikla(form, 1);
            Bekle(!goster.Checked && kutu.UseSystemPasswordChar && kutu.Text == "abc", "başka kayıt seçilince Göster kapanıyor");
            goster.Checked = true;
            Cagir(form, "temizle");
            Bekle(!goster.Checked && kutu.UseSystemPasswordChar, "temizleyince Göster kapanıyor");

            Bekle(liste.Columns.Contains("sif_kul_sifre") && !liste.Columns["sif_kul_sifre"].Visible, "listede şifre sütunu gizli");
            Bekle(liste.Columns.Contains("sif_kul_kod") && !liste.Columns["sif_kul_kod"].Visible, "listede sahip sütunu gizli");
            Bekle(liste.ReadOnly && !liste.AllowUserToAddRows && !liste.AllowUserToDeleteRows, "liste yalnız okunur");

            string resim = Environment.GetEnvironmentVariable("DIPL_EKRAN"); // istenirse ekran görüntüsü
            if (!string.IsNullOrEmpty(resim))
                using (var bmp = new System.Drawing.Bitmap(form.Width, form.Height))
                {
                    form.DrawToBitmap(bmp, new System.Drawing.Rectangle(0, 0, form.Width, form.Height));
                    bmp.Save(resim);
                }
        }
    }

    private static string Betik03()
    {
        return System.IO.File.ReadAllText(@"sql\03-kayit-sahibi-ve-sifreleme.sql");
    }

    private static object Deger(string baglanti, string sorgu)
    {
        using (var con = new SqlConnection(baglanti))
        using (var com = new SqlCommand(sorgu, con))
        {
            con.Open();
            return com.ExecuteScalar();
        }
    }

    private static void SahiplikTestleri(string baglanti)
    {
        Calistir(baglanti, "INSERT INTO KULLANICILAR (kul_kod, kul_ad, kul_pw) VALUES (N'ayse', N'Ayşe', N'aysePw')");

        // Oturum kodu kullanıcının yazdığı değil veritabanındaki kod
        string kod;
        Bekle(Giris.Dene("KUZEY", "eskiSifre", out kod) == "Kuzey" && kod == "kuzey", "kod veritabanından alınıyor");
        Bekle(Giris.Dene("kuzey   ", "eskiSifre", out kod) == "Kuzey" && kod == "kuzey", "sondaki boşluk koda geçmiyor");
        Bekle(Giris.Dene("kuzey", "yanlis", out kod) == null && kod == null, "yanlış şifrede kod dönmüyor");

        Calistir(baglanti, "INSERT INTO KULLANICILAR (kul_kod, kul_ad, kul_pw) VALUES (N'Ayse', N'İkinci', N'aysePw')");
        Bekle(Giris.Dene("ayse", "aysePw") == null, "aynı koddan iki satır varsa giriş yok");
        Calistir(baglanti, "DELETE FROM KULLANICILAR WHERE kul_ad = N'İkinci'");

        Myglobals.Aktif_kullanici_kodu = "kuzey";
        int no = SIFRELER.SIFRE_Kaydet(new SIFRELER.SIFRE { sif_site_adi = "kuzeyin" });
        int kuzeyAdet = SIFRELER.SIFRE_Listele().Rows.Count;

        Myglobals.Aktif_kullanici_kodu = "ayse";
        Bekle(SIFRELER.SIFRE_Listele().Rows.Count == 0, "başka kullanıcının kaydı görünmüyor");
        Bekle(SIFRELER.SIFRE_Kaydet(new SIFRELER.SIFRE { sif_RECno = no, sif_site_adi = "ele" }) == 0, "başkasının kaydı güncellenemiyor");
        Bekle(!SIFRELER.SIFRE_Sil(no), "başkasının kaydı silinemiyor");
        SIFRELER.SIFRE_Kaydet(new SIFRELER.SIFRE { sif_site_adi = "aysenin" });
        Bekle(SIFRELER.SIFRE_Listele().Rows.Count == 1, "kendi kaydını görüyor");

        Myglobals.Aktif_kullanici_kodu = "kuzey";
        Bekle(SIFRELER.SIFRE_Listele().Rows.Count == kuzeyAdet, "diğerinin kaydı listeye karışmıyor");
        Bekle((string)Deger(baglanti, "SELECT sif_site_adi FROM SIFRELER WHERE sif_RECno = " + no) == "kuzeyin", "kayıt değişmemiş");

        Myglobals.Aktif_kullanici_kodu = null;
        bool hata = false;
        try { SIFRELER.SIFRE_Listele(); }
        catch (InvalidOperationException) { hata = true; }
        Bekle(hata, "oturumsuz erişim yok");
        Myglobals.Aktif_kullanici_kodu = "kuzey";
    }

    // 03 betiği eski kayıtları yalnız tek kullanıcı varsa atar.
    private static void SahipAtamaTestleri()
    {
        foreach (bool tekKullanici in new[] { true, false })
            GeciciVeritabani(baglanti =>
            {
                Calistir(baglanti, "CREATE TABLE KULLANICILAR (kul_kod NCHAR(10), kul_ad NVARCHAR(50), kul_pw NVARCHAR(200) NOT NULL)");
                Calistir(baglanti, "CREATE TABLE SIFRELER (sif_RECno INT IDENTITY(1,1), sif_kul_sifre NVARCHAR(100), sif_notlar NVARCHAR(200))");
                Calistir(baglanti, "INSERT INTO KULLANICILAR VALUES (N'tek', N'Tek', N'x')");
                if (!tekKullanici) Calistir(baglanti, "INSERT INTO KULLANICILAR VALUES (N'iki', N'İki', N'x')");
                Calistir(baglanti, "INSERT INTO SIFRELER VALUES (N'a', N'n'), (N'b', NULL)");

                string mesaj = "";
                using (var con = new SqlConnection(baglanti))
                {
                    con.InfoMessage += (s, e) => mesaj += e.Message;
                    con.Open();
                    for (int i = 0; i < 2; i++)
                        using (var com = new SqlCommand(Betik03(), con)) com.ExecuteNonQuery();
                }

                int sahipsiz = (int)Deger(baglanti, "SELECT COUNT(*) FROM SIFRELER WHERE sif_kul_kod IS NULL");
                if (tekKullanici)
                {
                    Bekle(sahipsiz == 0 && (int)Deger(baglanti, "SELECT COUNT(*) FROM SIFRELER WHERE DATALENGTH(sif_kul_kod) = 6") == 2,
                        "tek kullanıcıda kayıtlar ona atanıyor (dolgusuz)");
                    Bekle(mesaj == "", "tek kullanıcıda uyarı yok");
                }
                else
                {
                    Bekle(sahipsiz == 2, "çok kullanıcıda kayıtlar sahipsiz kalıyor");
                    Bekle(mesaj.Contains("sahipsiz"), "sahipsiz kayıt bildiriliyor");
                }
            });
    }

    private static void GeciciVeritabani(Action<string> is_)
    {
        const string sunucu = @"Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;";
        string db = "DiplPaswKeys_Test_" + Guid.NewGuid().ToString("N");
        Calistir(sunucu, "CREATE DATABASE " + db);
        try
        {
            is_(sunucu + "Database=" + db + ";Pooling=False;");
        }
        finally
        {
            SqlConnection.ClearAllPools();
            Calistir(sunucu, "ALTER DATABASE " + db + " SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE " + db);
        }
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
