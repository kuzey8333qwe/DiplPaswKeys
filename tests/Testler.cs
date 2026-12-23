using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data.SqlClient;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows.Forms;
using DiplPaswKeys;
using DiplPaswKeys.CLS;
using DiplPaswKeys.MYMODELS;

// Çalıştırmak için: powershell -ExecutionPolicy Bypass -File tests\calistir.ps1
// Uçtan uca testler LocalDB'de geçici bir veritabanı açar ve sonunda siler.
internal static class Testler
{
    private static int gecen, kalan;
    private static TimeSpan saat; // giriş bekletmesi için sahte saat

    private static void Bekle(bool kosul, string ad)
    {
        if (kosul) gecen++;
        else { kalan++; Console.WriteLine("KALDI: " + ad); }
    }

    // Gruplar birbirine bağlı değildir (her biri kendi geçici veritabanını açar): calistir.ps1 onları ayrı süreçlerde,
    // aynı anda çalıştırır. "zamanlama" süre ölçtüğü için en sonda tek başına çalışır.
    private static readonly Dictionary<string, Action> gruplar = new Dictionary<string, Action>
    {
        { "temel", () => { HakkimdaTestleri(); MarkaTestleri(); AyarTestleri(); HashTestleri(); } },
        { "baglanti", BaglantiTestleri },
        { "sema", () => { SahipAtamaTestleri(); SemaTestleri(); } },
        { "giris", GirisTestleri },
        { "kayit", KayitGrubu },
        { "kasa", KasaGrubu },
        { "ekran", EkranGrubu },
        { "zamanlama", ZamanlamaTestleri },
    };

    [STAThread]
    private static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        if (args.Length == 1 && args[0] == "--gruplar")
        {
            foreach (string ad in gruplar.Keys) Console.WriteLine(ad);
            return 0;
        }
        Action grup;
        if (args.Length != 1 || !gruplar.TryGetValue(args[0], out grup))
        {
            Console.WriteLine("Grup adı gerekli: " + string.Join(", ", gruplar.Keys));
            return 2;
        }

        Giris.Saat = () => saat;
        try
        {
            grup();
        }
        catch (Exception ex)
        {
            Console.WriteLine("ÇÖKTÜ: " + ex);
            return 2;
        }
        Console.WriteLine(gecen + " geçti, " + kalan + " kaldı");
        return kalan == 0 ? 0 : 1;
    }

    // Her çağrı bağlantısını kapatmalı: küçük bir havuzda, havuzdan çok çağrı yapılır.
    // Açık kalan bağlantı havuzu doldurur ve Open() zaman aşımına düşer (InvalidOperationException).
    private static void BaglantiTestleri()
    {
        GeciciVeritabani(baglanti =>
        {
            int basarili = 0, hata = 0;
            try
            {
                Baglan(baglanti.Replace("Pooling=False;", "Max Pool Size=3;Connect Timeout=3;"));
                for (int i = 0; i < 10; i++)
                {
                    SQLConnectionClass.Baglanti();
                    if ((int)SQLConnectionClass.Command("SELECT @x", new SqlParameter("@x", i)) == i
                        && (int)SQLConnectionClass.Table("SELECT @x", new SqlParameter("@x", i)).Rows[0][0] == i) basarili++;
                    if (Firlatir<SqlException>(() => SQLConnectionClass.Command("SELECT * FROM yok"))) hata++;
                    if (Firlatir<SqlException>(() => SQLConnectionClass.Table("SELECT * FROM yok"))) hata++;
                }
            }
            catch (InvalidOperationException ex)
            {
                Console.WriteLine(ex.Message);
            }
            Bekle(basarili == 10, "havuzdan çok Command ve Table çağrısı takılmıyor");
            Bekle(hata == 20, "SQL hatası çağırana fırlıyor, bağlantı yine kapanıyor");
        });
    }

    // schema.sql sıfırdan kurulumda yetiyor mu: ilk kullanıcıyı ekle, gir, kayıt yaz.
    private static void SemaTestleri()
    {
        const string sunucu = @"Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;";
        string db = "DiplPaswKeys_Sema_" + Guid.NewGuid().ToString("N");
        string betik = System.IO.File.ReadAllText(@"sql\schema.sql").Replace("Dipp_pass_keys", db);
        string baglanti = sunucu + "Database=" + db + ";Pooling=False;";
        try
        {
            // GO bir SQL komutu değil, SSMS'in ayırıcısıdır: burada parçalara bölüyoruz.
            for (int kez = 0; kez < 2; kez++)
                KilitliyseYineDene(() =>
                {
                    using (var con = new SqlConnection(sunucu + "Pooling=False;"))
                    {
                        con.Open();
                        foreach (string parca in System.Text.RegularExpressions.Regex.Split(betik, @"(?m)^GO\s*$"))
                            if (parca.Trim().Length > 0)
                                using (var com = new SqlCommand(parca, con)) com.ExecuteNonQuery();
                    }
                });
            Bekle(true, "schema.sql iki kez çalışıyor");

            typeof(SQLConnectionClass)
                .GetField("SQLConnectionString", BindingFlags.NonPublic | BindingFlags.Static)
                .SetValue(null, baglanti);
            SQLConnectionClass.Baglanti();
            saat += TimeSpan.FromMinutes(5); // önceki testlerin giriş bekletmesi dolsun

            // README'deki "ilk kullanıcı" adımı
            Calistir(baglanti, "INSERT INTO KULLANICILAR (kul_kod, kul_ad, kul_pw) VALUES (N'ilk', N'İlk Kullanıcı', N'IlkSifre1')");
            Bekle(Giris.Dene("ilk", "IlkSifre1") == "İlk Kullanıcı", "yeni kurulumda ilk giriş");
            Bekle(ParolaHash.HashMi((string)Deger(baglanti, "SELECT kul_pw FROM KULLANICILAR")), "ilk girişte hash sütuna sığıyor");

            Oturum("ilk", "IlkSifre1");
            string uzun = new string('ş', 3000);
            int no = SIFRELER.SIFRE_Kaydet(new SIFRELER.SIFRE { sif_site_adi = "site", sif_kul_sifre = "gizli", sif_notlar = uzun });
            var liste = SIFRELER.SIFRE_Listele();
            Bekle(no == 1 && liste.Rows.Count == 1, "yeni kurulumda kayıt ekleme ve listeleme");
            Bekle(Kasa.Coz(Kasa.NotAlani, (string)liste.Rows[0]["sif_notlar"]) == uzun, "uzun not kırpılmadan saklanıyor");
            Bekle(SIFRELER.SIFRE_Sil(no), "yeni kurulumda silme");
        }
        finally
        {
            Kasa.Kapat();
            SqlConnection.ClearAllPools();
            Calistir(sunucu, "IF DB_ID(N'" + db + "') IS NOT NULL BEGIN ALTER DATABASE " + db
                + " SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE " + db + " END");
        }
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

    // Testler gerçek veritabanına bağlanmaz: App.config yalnız okunur.
    private static void AyarTestleri()
    {
        var harita = new ExeConfigurationFileMap { ExeConfigFilename = System.IO.Path.GetFullPath("App.config") };
        var ayarlar = ConfigurationManager.OpenMappedExeConfiguration(harita, ConfigurationUserLevel.None)
            .ConnectionStrings.ConnectionStrings;
        Bekle(SQLConnectionClass.AyardanOku(ayarlar) == @"Server=.\SQLEXPRESS;Database=Dipp_pass_keys;Trusted_Connection=True;",
            "App.config'deki bağlantı dizesi");

        // Test programının config dosyası yok: eksik ayar anlaşılır hata vermeli
        string mesaj = "";
        try { SQLConnectionClass.Baglanti(); }
        catch (ConfigurationErrorsException ex) { mesaj = ex.Message; }
        Bekle(mesaj.Contains("connectionStrings") && mesaj.Contains("DiplPaswKeys"), "eksik ayarda anlaşılır hata");
        Bekle(!System.IO.File.ReadAllText(@"CLS\SQLConnectionClass.cs").Contains("Trusted_Connection"), "bağlantı dizesi kodda değil");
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
        GeciciVeritabani(baglanti =>
        {
            Baglan(baglanti); // App.config yerine geçici veritabanı: gerçek veritabanına bağlanılmaz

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

            KilitTestleri();
        });
    }

    // Geçici veritabanı + giriş şifresi hash'li "kuzey" kullanıcısı
    private static void KuzeyliVeritabani(Action<string> is_)
    {
        GeciciVeritabani(baglanti =>
        {
            Calistir(baglanti, "CREATE TABLE KULLANICILAR (kul_kod NVARCHAR(20), kul_ad NVARCHAR(50), kul_pw NVARCHAR(200) NOT NULL)");
            Calistir(baglanti, "INSERT INTO KULLANICILAR VALUES (N'kuzey', N'Kuzey', N'" + ParolaHash.Olustur("eskiSifre") + "')");
            Baglan(baglanti);
            is_(baglanti);
        });
    }

    private const string SifreTablosu = "CREATE TABLE SIFRELER (sif_RECno INT IDENTITY(1,1), sif_site_adi NVARCHAR(10), sif_site_url NVARCHAR(100), "
        + "sif_kul_adi_mail NVARCHAR(100), sif_kul_sifre NVARCHAR(100), sif_notlar NVARCHAR(200), sif_kayit_tarih DATETIME, sif_guncelleme_tarih DATETIME)";

    private static void KayitGrubu()
    {
        KuzeyliVeritabani(baglanti =>
        {
            KayitTestleri(baglanti);
            GizlilikTestleri();
            SahiplikTestleri(baglanti);
        });
    }

    private static void KasaGrubu()
    {
        KuzeyliVeritabani(baglanti =>
        {
            Calistir(baglanti, "INSERT INTO KULLANICILAR VALUES (N'ayse', N'Ayşe', N'" + ParolaHash.Olustur("aysePw") + "')");
            Calistir(baglanti, SifreTablosu);
            Calistir(baglanti, Betik03());
            KasaTestleri(baglanti);
            OturumTestleri(baglanti);
        });
    }

    private static void EkranGrubu()
    {
        KuzeyliVeritabani(baglanti =>
        {
            Calistir(baglanti, SifreTablosu);
            Calistir(baglanti, Betik03());
            Oturum("kuzey", "eskiSifre");
            SIFRELER.SIFRE_Kaydet(new SIFRELER.SIFRE { sif_site_adi = "banka", sif_kul_sifre = "abc", sif_notlar = "not" });
            KayitEkraniTestleri(baglanti);
            GorunumTestleri();
        });
    }

    private static void Degistir(object nesne, string ad, object deger)
    {
        nesne.GetType().GetField(ad, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(nesne, deger);
    }

    private static void KayitEkraniTestleri(string baglanti)
    {
        using (Anaform form = AnaformAc())
        {
            string uyari = null, hata = null;
            Degistir(form, "Uyar", (Action<string>)(m => uyari = m));
            Degistir(form, "HataKutusu", (Action<string>)(m => hata = m));
            var no = Alan<TextBox>(form, "txtKayitNo");
            var siteAdi = Alan<TextBox>(form, "txtSiteAdi");
            var liste = Alan<DataGridView>(form, "dataGridView1");

            Bekle(no.ReadOnly, "kayıt numarası elle değiştirilemiyor");

            SatiraTikla(form, 0);
            Cagir(form, "btn_yeni_Click", null, EventArgs.Empty);
            string alanlar = siteAdi.Text;
            foreach (string ad in new[] { "txtSiteUrl", "txtKullaniciAdiMail", "txtSifre", "txtNotlar" }) alanlar += Alan<TextBox>(form, ad).Text;
            Bekle(no.Text == "0" && alanlar == "", "+ yeni kayıt için alanları temizliyor");

            siteAdi.Text = "   ";
            Cagir(form, "btnKaydet_Click", null, EventArgs.Empty);
            Bekle(uyari == "Site adı boş olamaz." && (int)Deger(baglanti, "SELECT COUNT(*) FROM SIFRELER") == 1, "site adı boşken yeni kayıt yok");
            SatiraTikla(form, 0);
            siteAdi.Text = "";
            Cagir(form, "btnKaydet_Click", null, EventArgs.Empty);
            Bekle(Metin(baglanti, "SELECT sif_site_adi FROM SIFRELER") == "banka", "site adı boşken eski kayıt değişmiyor");

            // Olmayan veritabanı: liste alınamaz
            typeof(SQLConnectionClass).GetField("SQLConnectionString", BindingFlags.NonPublic | BindingFlags.Static)
                .SetValue(null, @"Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;Pooling=False;Database=yok_" + Guid.NewGuid().ToString("N"));
            bool coktu = Firlatir<TargetInvocationException>(() => Cagir(form, "Griddoldur"));
            Bekle(!coktu && hata != null && hata.StartsWith("Liste alınamadı: "), "liste hatası mesajla gösteriliyor");
            Bekle(liste.Rows.Count == 1, "eldeki liste duruyor");
            Baglan(baglanti);
        }
    }

    private static void GorunumTestleri()
    {
        using (var login = new Login())
        {
            Bekle(login.Text == Myglobals.Marka + " - Giriş", "giriş penceresi başlığı");
            Bekle(login.AcceptButton == Alan<Button>(login, "button1") && login.CancelButton == Alan<Button>(login, "button2"), "Enter giriş, Esc kapat");
        }
        using (Anaform form = AnaformAc())
        {
            Bekle(form.Text == Myglobals.Marka + " - Şifre Kayıtları", "kayıt penceresi başlığı");

            var liste = Alan<DataGridView>(form, "dataGridView1");
            var basliklar = new List<string>();
            foreach (DataGridViewColumn sutun in liste.Columns)
                if (sutun.Visible) basliklar.Add(sutun.HeaderText);
            Bekle(string.Join("|", basliklar) == "Kayıt No|Site Adı|Site URL|Kullanıcı Adı / Mail|Kayıt Tarihi|Güncelleme Tarihi", "sütun başlıkları");
            Bekle(liste.SelectionMode == DataGridViewSelectionMode.FullRowSelect, "tam satır seçimi");

            foreach (string ad in new[] { "button1", "button2", "button3", "button4" })
                Bekle(typeof(Anaform).GetField(ad, BindingFlags.NonPublic | BindingFlags.Instance) == null, "gizli düğme yok: " + ad);

            var sira = new List<string> { form.ActiveControl.Name };
            for (int i = 0; i < 8; i++)
            {
                form.SelectNextControl(form.ActiveControl, true, true, true, true);
                sira.Add(form.ActiveControl.Name);
            }
            Bekle(string.Join(" ", sira) == "txtSiteAdi txtSiteUrl txtKullaniciAdiMail txtSifre chkSifreGoster txtNotlar btnKaydet btn_temizle btnSil",
                "Tab sırası: " + string.Join(" ", sira));
        }
        string kaynak = System.IO.File.ReadAllText("Anaform.cs") + System.IO.File.ReadAllText("Login.cs");
        Bekle(System.Text.RegularExpressions.Regex.Matches(kaynak, "Programdan çıkılsın mı\\?").Count == 1 && !kaynak.Contains("giriş panelinden"),
            "çıkış sorusu tek yerde");
    }

    private static void KayitTestleri(string baglanti)
    {
        Calistir(baglanti, SifreTablosu);
        Calistir(baglanti, Betik03());
        Calistir(baglanti, Betik03());
        Bekle(true, "03 betiği iki kez çalışıyor");
        Oturum("kuzey", "eskiSifre");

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
            Bekle(liste.Columns.Contains("sif_notlar") && !liste.Columns["sif_notlar"].Visible, "listede not sütunu gizli");
            Bekle(((string)liste.Rows[1].Cells["sif_kul_sifre"].Value).StartsWith("AES1$"), "liste şifreli metni taşıyor");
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

        Oturum("kuzey", "eskiSifre");
        int no = SIFRELER.SIFRE_Kaydet(new SIFRELER.SIFRE { sif_site_adi = "kuzeyin" });
        int kuzeyAdet = SIFRELER.SIFRE_Listele().Rows.Count;

        // Giriş şifresi hash'e çevrilmeden kasa açılmaz (02 betiği çalışmamış kurulum)
        Bekle(Firlatir<CryptographicException>(() => Kasa.Ac("ayse", "aysePw"))
            && Metin(baglanti, "SELECT kul_anahtar FROM KULLANICILAR WHERE kul_kod = N'ayse'") == null, "düz metin giriş şifresiyle kasa açılmıyor");
        Bekle(Giris.Dene("ayse", "aysePw") == "Ayşe", "giriş şifreyi hash'e çeviriyor");
        Oturum("ayse", "aysePw");
        Bekle(SIFRELER.SIFRE_Listele().Rows.Count == 0, "başka kullanıcının kaydı görünmüyor");
        Bekle(SIFRELER.SIFRE_Kaydet(new SIFRELER.SIFRE { sif_RECno = no, sif_site_adi = "ele" }) == 0, "başkasının kaydı güncellenemiyor");
        Bekle(!SIFRELER.SIFRE_Sil(no), "başkasının kaydı silinemiyor");
        SIFRELER.SIFRE_Kaydet(new SIFRELER.SIFRE { sif_site_adi = "aysenin" });
        Bekle(SIFRELER.SIFRE_Listele().Rows.Count == 1, "kendi kaydını görüyor");

        Oturum("kuzey", "eskiSifre");
        Bekle(SIFRELER.SIFRE_Listele().Rows.Count == kuzeyAdet, "diğerinin kaydı listeye karışmıyor");
        Bekle((string)Deger(baglanti, "SELECT sif_site_adi FROM SIFRELER WHERE sif_RECno = " + no) == "kuzeyin", "kayıt değişmemiş");

        Myglobals.Aktif_kullanici_kodu = null;
        bool hata = false;
        try { SIFRELER.SIFRE_Listele(); }
        catch (InvalidOperationException) { hata = true; }
        Bekle(hata, "oturumsuz erişim yok");
        Myglobals.Aktif_kullanici_kodu = "kuzey";
    }

    private static void Oturum(string kod, string parola)
    {
        Kasa.Ac(kod, parola);
        Myglobals.Aktif_kullanici_kodu = Kasa.Sahip;
    }

    private static bool Firlatir<T>(Action is_) where T : Exception
    {
        try { is_(); }
        catch (T) { return true; }
        return false;
    }

    private static string Metin(string baglanti, string sorgu)
    {
        return Deger(baglanti, sorgu) as string;
    }

    private static void KasaTestleri(string baglanti)
    {
        Oturum("kuzey", "eskiSifre");
        const string gizli = "Çok Gizli-Parola_42 ", not = "pin: 9876\r\nğüşİ";
        int no = SIFRELER.SIFRE_Kaydet(new SIFRELER.SIFRE { sif_site_adi = "kasa", sif_kul_sifre = gizli, sif_notlar = not });
        string s = "FROM SIFRELER WHERE sif_RECno = " + no;
        string sifreli = Metin(baglanti, "SELECT sif_kul_sifre " + s), sifreliNot = Metin(baglanti, "SELECT sif_notlar " + s);
        Bekle(sifreli.StartsWith("AES1$") && sifreliNot.StartsWith("AES1$") && !sifreli.Contains("Gizli") && !sifreliNot.Contains("9876"),
            "yeni kayıt şifreli yazılıyor");
        Bekle(Kasa.Coz(Kasa.SifreAlani, sifreli) == gizli && Kasa.Coz(Kasa.NotAlani, sifreliNot) == not, "şifreli kayıt çözülüyor");
        Bekle(Kasa.Sifrele(Kasa.SifreAlani, gizli) != sifreli, "her şifrelemede yeni IV");

        SIFRELER.SIFRE_Kaydet(new SIFRELER.SIFRE { sif_RECno = no, sif_site_adi = "kasa", sif_kul_sifre = "yeniGizli", sif_notlar = not });
        sifreli = Metin(baglanti, "SELECT sif_kul_sifre " + s);
        Bekle(sifreli.StartsWith("AES1$") && Kasa.Coz(Kasa.SifreAlani, sifreli) == "yeniGizli", "güncelleme şifreli yazılıyor");

        // Her baytı tek tek değiştir (IV, şifreli metin, MAC): hiçbiri kabul edilmemeli
        byte[] paket = Convert.FromBase64String(sifreli.Substring(5));
        int kabul = 0;
        for (int i = 0; i < paket.Length; i++)
        {
            byte[] bozuk = (byte[])paket.Clone();
            bozuk[i] ^= 1;
            if (!Firlatir<CryptographicException>(() => Kasa.Coz(Kasa.SifreAlani, "AES1$" + Convert.ToBase64String(bozuk)))) kabul++;
        }
        Bekle(kabul == 0, "tek bayt değişince reddediliyor");
        foreach (string bozuk in new[] { "düz metin", "AES1$", "AES1$!!", sifreli.Substring(0, sifreli.Length - 8) })
            Bekle(Firlatir<CryptographicException>(() => Kasa.Coz(Kasa.SifreAlani, bozuk)), "bozuk veri reddediliyor: " + bozuk);
        Bekle(Firlatir<CryptographicException>(() => Kasa.Coz(Kasa.NotAlani, sifreli)), "başka alanın metni kabul edilmiyor");

        // Aynı anahtar, farklı kullanıcı kodu: MAC tutmamalı
        PropertyInfo sahip = typeof(Kasa).GetProperty("Sahip");
        sahip.SetValue(null, "ayse");
        Bekle(Firlatir<CryptographicException>(() => Kasa.Coz(Kasa.SifreAlani, sifreli)), "bağlam kullanıcı koduna bağlı");

        Oturum("ayse", "aysePw");
        Bekle(Firlatir<CryptographicException>(() => Kasa.Coz(Kasa.SifreAlani, sifreli)), "başka kullanıcının metni kabul edilmiyor");

        Kasa.Kapat();
        Bekle(Firlatir<InvalidOperationException>(() => Kasa.Sifrele(Kasa.SifreAlani, "x")), "kasa kapalıyken şifreleme yok");
        Bekle(Firlatir<InvalidOperationException>(() => Kasa.Coz(Kasa.SifreAlani, sifreli)), "kasa kapalıyken çözme yok");
        Bekle(Firlatir<InvalidOperationException>(() => SIFRELER.SIFRE_Kaydet(new SIFRELER.SIFRE { sif_site_adi = "x" })), "kasa kapalıyken kayıt yok");

        // Anahtar
        const string anahtarSorgu = "SELECT kul_anahtar FROM KULLANICILAR WHERE kul_kod = N'kuzey'";
        string anahtar = Metin(baglanti, anahtarSorgu);
        Bekle(anahtar.StartsWith("KASA1$600000$") && anahtar.Length <= 400, "anahtar sarılı saklanıyor");
        Bekle(anahtar.Split('$')[2] != Sifre(baglanti).Split('$')[2], "anahtar tuzu hash tuzundan ayrı");
        Bekle(Firlatir<CryptographicException>(() => Kasa.Ac("kuzey", "yanlis")), "yanlış parolayla kasa açılmıyor");
        Bekle(Kasa.Sahip == null, "başarısız açılışta kasa kapalı");
        Bekle(Metin(baglanti, anahtarSorgu) == anahtar, "yanlış parola anahtarı değiştirmiyor");
        Kasa.Ac("KUZEY  ", "eskiSifre   ");
        Bekle(Kasa.Sahip == "kuzey" && Kasa.Coz(Kasa.SifreAlani, sifreli) == "yeniGizli", "harf/boşluk farkı kasayı etkilemiyor");

        foreach (string kotu in new[] { "", "bozuk", "KASA1$1$" + anahtar.Split('$')[2] + "$" + anahtar.Split('$')[3],
            "KASA1$2000000000$" + anahtar.Split('$')[2] + "$" + anahtar.Split('$')[3] })
        {
            Calistir(baglanti, "UPDATE KULLANICILAR SET kul_anahtar = N'" + kotu + "' WHERE kul_kod = N'kuzey'");
            Bekle(Firlatir<CryptographicException>(() => Kasa.Ac("kuzey", "eskiSifre")) && Metin(baglanti, anahtarSorgu) == kotu,
                "çözülemeyen anahtarın üstüne yazılmıyor: " + kotu);
        }
        Calistir(baglanti, "UPDATE KULLANICILAR SET kul_anahtar = N'" + anahtar + "' WHERE kul_kod = N'kuzey'");

        string ayseAnahtar = Metin(baglanti, "SELECT kul_anahtar FROM KULLANICILAR WHERE kul_kod = N'ayse'");
        Calistir(baglanti, "UPDATE KULLANICILAR SET kul_anahtar = N'" + anahtar + "' WHERE kul_kod = N'ayse'");
        Bekle(Firlatir<CryptographicException>(() => Kasa.Ac("ayse", "eskiSifre")), "başkasının anahtarı kopyalanınca açılmıyor");
        Calistir(baglanti, "UPDATE KULLANICILAR SET kul_anahtar = N'" + ayseAnahtar + "' WHERE kul_kod = N'ayse'");

        // Eski düz metin kayıtlar açılışta şifrelenir; başkasınınkine ve sahipsize dokunulmaz
        Calistir(baglanti, "INSERT INTO SIFRELER (sif_site_adi, sif_kul_sifre, sif_notlar, sif_kul_kod) VALUES "
            + "(N'eski1', N'duzSifre ', N'düz not', N'kuzey'), (N'eski2', N'', NULL, N'kuzey'), "
            + "(N'eski3', N'ayseDuz', N'x', N'ayse'), (N'eski4', N'sahipsizDuz', N'y', NULL)");
        Oturum("kuzey", "eskiSifre");
        string e1 = Metin(baglanti, "SELECT sif_kul_sifre FROM SIFRELER WHERE sif_site_adi = N'eski1'");
        string n1 = Metin(baglanti, "SELECT sif_notlar FROM SIFRELER WHERE sif_site_adi = N'eski1'");
        Bekle(e1.StartsWith("AES1$") && n1.StartsWith("AES1$"), "eski düz metin kayıt açılışta şifreleniyor");
        Bekle(Kasa.Coz(Kasa.SifreAlani, e1) == "duzSifre " && Kasa.Coz(Kasa.NotAlani, n1) == "düz not", "eski kayıt aynen çözülüyor");
        Bekle((int)Deger(baglanti, "SELECT COUNT(*) FROM SIFRELER WHERE sif_site_adi = N'eski2' AND DATALENGTH(sif_kul_sifre) = 0 AND sif_notlar IS NULL") == 1,
            "boş ve NULL alanlar olduğu gibi");
        Bekle((int)Deger(baglanti, "SELECT COUNT(*) FROM SIFRELER WHERE sif_kul_sifre IN (N'ayseDuz', N'sahipsizDuz')") == 2,
            "başkasının ve sahipsiz kayda dokunulmuyor");
        Oturum("kuzey", "eskiSifre");
        Bekle(Metin(baglanti, "SELECT sif_kul_sifre FROM SIFRELER WHERE sif_site_adi = N'eski1'") == e1, "ikinci açılışta yeniden şifrelenmiyor");

        Oturum("ayse", "aysePw");
        Oturum("kuzey", "eskiSifre");
        Bekle((int)Deger(baglanti, "SELECT COUNT(*) FROM SIFRELER WHERE sif_kul_kod IS NOT NULL AND "
            + "((ISNULL(sif_kul_sifre, N'') <> N'' AND sif_kul_sifre NOT LIKE N'AES1$%') OR (ISNULL(sif_notlar, N'') <> N'' AND sif_notlar NOT LIKE N'AES1$%'))") == 0,
            "veritabanında sahipli düz metin yok");

        // Ekranda bozuk kayıt: alanlar boş, Kaydet kapalı, uygulama çökmüyor
        Calistir(baglanti, "UPDATE SIFRELER SET sif_notlar = N'AES1$AAAA' WHERE sif_RECno = " + no);
        using (Anaform form = AnaformAc())
        {
            string uyari = null;
            form.GetType().GetField("Uyar", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(form, (Action<string>)(m => uyari = m));
            var liste = Alan<DataGridView>(form, "dataGridView1");
            int saglam = -1, bozuk = -1;
            for (int i = 0; i < liste.Rows.Count; i++)
            {
                if ((int)liste.Rows[i].Cells["sif_RECno"].Value == no) bozuk = i;
                else if ((string)liste.Rows[i].Cells["sif_site_adi"].Value == "eski1") saglam = i;
            }
            SatiraTikla(form, saglam);
            Bekle(Alan<TextBox>(form, "txtSifre").Text == "duzSifre " && Alan<TextBox>(form, "txtNotlar").Text == "düz not", "tıklanan kayıt çözülüyor");
            SatiraTikla(form, bozuk);
            Bekle(uyari != null && uyari.Contains("çözülemedi"), "bozuk kayıtta mesaj");
            Bekle(Alan<TextBox>(form, "txtSifre").Text == "" && Alan<TextBox>(form, "txtNotlar").Text == "" && Alan<TextBox>(form, "txtSiteAdi").Text == "",
                "bozuk kayıtta alanlar boş");
            Bekle(!Alan<Button>(form, "btnKaydet").Enabled, "bozuk kaydın üstüne kaydedilemiyor");
            SatiraTikla(form, saglam);
            Bekle(Alan<Button>(form, "btnKaydet").Enabled, "sağlam kayıtta Kaydet açılıyor");
        }
    }

    // Login akışı: doğrula, kasayı aç, oturumu kur
    private static void OturumTestleri(string baglanti)
    {
        Kasa.Kapat();
        Myglobals.Aktif_kullanici_kodu = null;
        MethodInfo ac = typeof(Login).GetMethod("OturumAc", BindingFlags.NonPublic | BindingFlags.Static);
        object[] p = { "KUZEY", "eskiSifre", null };
        var sure = System.Diagnostics.Stopwatch.StartNew();
        bool girildi = (bool)ac.Invoke(null, p);
        Console.WriteLine("Giriş süresi (doğrulama + kasa): " + sure.ElapsedMilliseconds + " ms");
        Bekle(girildi && Myglobals.Aktif_kullanici_kodu == "kuzey" && Kasa.Sahip == "kuzey", "giriş kasayı açıyor");

        // 03 betiği çalışmamış veritabanı
        Kasa.Kapat();
        Myglobals.Aktif_kullanici_kodu = null;
        GeciciVeritabani(eski =>
        {
            Calistir(eski, "CREATE TABLE KULLANICILAR (kul_kod NVARCHAR(20), kul_ad NVARCHAR(50), kul_pw NVARCHAR(200) NOT NULL)");
            Calistir(eski, "INSERT INTO KULLANICILAR VALUES (N'eski', N'Eski', N'pw')");
            Baglan(eski);
            object[] q = { "eski", "pw", null };
            Bekle(!(bool)ac.Invoke(null, q) && ((string)q[2]).Contains("03-kayit-sahibi-ve-sifreleme.sql"), "betik çalışmadıysa giriş yok, betik söyleniyor");
            Bekle(Myglobals.Aktif_kullanici_kodu == null && Kasa.Sahip == null, "başarısız girişte oturum yok");
        });
        Baglan(baglanti);
    }

    private static bool Gir(string parola)
    {
        return Giris.Dene("kuzey", parola) != null;
    }

    private static void KilitTestleri()
    {
        saat += TimeSpan.FromSeconds(31);
        Bekle(Gir("eskiSifre"), "bekletme testi öncesi giriş");

        for (int i = 0; i < 4; i++) Gir("yanlis");
        Bekle(Giris.KalanBekleme == TimeSpan.Zero && Gir("eskiSifre"), "4 yanlışta bekletme yok");
        for (int i = 0; i < 4; i++) Gir("yanlis");
        Bekle(Giris.KalanBekleme == TimeSpan.Zero, "başarılı giriş sayacı sıfırlıyor");

        Giris.Dene("yok", "yanlis"); // 5. yanlış; olmayan kullanıcı da sayılır
        Bekle(Giris.KalanBekleme == TimeSpan.FromSeconds(30), "5 yanlışta 30 sn bekletme");
        Bekle(!Gir("eskiSifre"), "beklerken doğru şifre de kabul edilmiyor");

        object[] p = { "kuzey", "eskiSifre", null };
        typeof(Login).GetMethod("OturumAc", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, p);
        Bekle(((string)p[2]).Contains("30 saniye"), "ekranda bekleme süresi");

        saat += TimeSpan.FromSeconds(29);
        Bekle(!Gir("eskiSifre"), "29. saniyede hâlâ bekliyor");
        saat += TimeSpan.FromSeconds(1);
        Bekle(Gir("eskiSifre"), "30 sn sonra giriş açılıyor");
    }

    // Olmayan kullanıcı ile yanlış şifre benzer sürmeli
    private static void ZamanlamaTestleri()
    {
        KuzeyliVeritabani(baglanti => SureleriOlc());
    }

    private static void SureleriOlc()
    {
        Gir("eskiSifre"); // ilk bağlantının süresi ölçüme karışmasın
        var olcer = System.Diagnostics.Stopwatch.StartNew();
        Gir("yanlis");
        long varOlan = olcer.ElapsedMilliseconds;
        olcer.Restart();
        Giris.Dene("yok", "yanlis");
        long olmayan = olcer.ElapsedMilliseconds;
        Console.WriteLine("Yanlış şifre: " + varOlan + " ms, olmayan kullanıcı: " + olmayan + " ms");
        Bekle(olmayan > varOlan / 2 && olmayan < varOlan * 2, "olmayan kullanıcıda aynı maliyet");
        Bekle(!ParolaHash.Dogrula("yanlis", ParolaHash.SahteKayit) && ParolaHash.HashMi(ParolaHash.SahteKayit), "sahte kayıt eşleşmiyor");
    }

    private static void Baglan(string baglanti)
    {
        typeof(SQLConnectionClass)
            .GetField("SQLConnectionString", BindingFlags.NonPublic | BindingFlags.Static)
            .SetValue(null, baglanti);
        SQLConnectionClass.Baglanti();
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
        KilitliyseYineDene(() => Calistir(sunucu, "CREATE DATABASE " + db));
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

    // Aynı anda çalışan gruplar CREATE DATABASE'de "model" kilidine takılabilir (hata 1807): biraz bekleyip yeniden dene.
    private static void KilitliyseYineDene(Action is_)
    {
        for (int deneme = 1; ; deneme++)
        {
            try
            {
                is_();
                return;
            }
            catch (SqlException ex) when (ex.Number == 1807 && deneme < 30)
            {
                System.Threading.Thread.Sleep(500);
            }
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
