using System;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace DiplPaswKeys.CLS
{
    // Saklanan şifre ve notlar burada şifrelenir.
    // Her kullanıcının rastgele bir veri anahtarı vardır (32 bayt AES + 32 bayt HMAC). Bu anahtar,
    // giriş şifresinden PBKDF2 ile türetilen ikinci bir anahtarla sarılıp KULLANICILAR.kul_anahtar'da durur:
    //   KASA1$tekrar$tuz(base64)$base64(iv|şifreli|mac)
    // Kayıt alanlarının biçimi: AES1$base64(iv|şifreli|mac)
    // Tuz, kul_pw'deki hash'in tuzundan ayrıdır; veritabanındaki hash'ten anahtar çıkmaz.
    public static class Kasa
    {
        public const string SifreAlani = "sifre";
        public const string NotAlani = "not";

        private const string VeriOnek = "AES1$";
        private const string AnahtarOnek = "KASA1$";
        private const int TekrarSayisi = 600000;    // aynı zamanda alt sınır: daha zayıf kayıt kabul edilmez
        private const int EnFazlaTekrar = 10000000; // bozuk/kötü niyetli kayıt uygulamayı kilitlemesin
        private const int TuzBoyu = 16;
        private const int AnahtarBoyu = 64;         // ilk 32 bayt AES, son 32 bayt HMAC
        private const int IvBoyu = 16;
        private const int BlokBoyu = 16;
        private const int MacBoyu = 32;

        private static byte[] anahtar; // yalnız bellekte; Kasa kapalıyken null

        // Kasanın açık olduğu kullanıcının veritabanındaki kodu (kapalıyken null).
        public static string Sahip { get; private set; }

        public static void Kapat()
        {
            if (anahtar != null) Array.Clear(anahtar, 0, anahtar.Length);
            anahtar = null;
            Sahip = null;
        }

        // Giriş doğrulandıktan sonra çağrılır. Anahtar yoksa oluşturur, varsa çözer;
        // ardından kullanıcının düz metin kalmış eski kayıtlarını şifreler.
        public static void Ac(string kod, string parola)
        {
            Kapat();
            parola = parola.TrimEnd(' '); // Giris eski kayıtta şifreyi kırpıyor: aynısı kullanılır

            string dbKod, kayit;
            Oku(kod, out dbKod, out kayit);
            if (kayit == null)
            {
                // "IS NULL": var olan bir anahtarın üstüne hiçbir durumda yazılmaz.
                SQLConnectionClass.Command(
                    "UPDATE KULLANICILAR SET kul_anahtar = @anahtar WHERE kul_kod = @kod AND kul_anahtar IS NULL",
                    new SqlParameter("@anahtar", Sar(Rastgele(AnahtarBoyu), dbKod, parola)),
                    new SqlParameter("@kod", kod));
                Oku(kod, out dbKod, out kayit); // gerçekten saklanan anahtar kullanılır
            }

            anahtar = SarmayiCoz(kayit, dbKod, parola);
            Sahip = dbKod;
            try
            {
                DuzMetinleriSifrele();
            }
            catch
            {
                Kapat();
                throw;
            }
        }

        public static string Sifrele(string alan, string metin)
        {
            AcikOlmali();
            return VeriOnek + Paketle(anahtar, VeriOnek, Sahip, alan, Encoding.UTF8.GetBytes(metin ?? ""));
        }

        // Boş alan boş döner. Bozuk, değiştirilmiş ya da başka kullanıcıya/alana ait veri CryptographicException verir.
        public static string Coz(string alan, string veri)
        {
            AcikOlmali();
            if (string.IsNullOrEmpty(veri)) return "";
            if (!veri.StartsWith(VeriOnek, StringComparison.Ordinal)) throw Bozuk();
            return Encoding.UTF8.GetString(Ayikla(anahtar, VeriOnek, Sahip, alan, veri.Substring(VeriOnek.Length)));
        }

        private static void AcikOlmali()
        {
            if (anahtar == null) throw new InvalidOperationException("Kasa kapalı: önce giriş yapılmalı.");
        }

        private static CryptographicException Bozuk()
        {
            return new CryptographicException("Şifreli veri bozuk ya da bu anahtara ait değil.");
        }

        private static void Oku(string kod, out string dbKod, out string kayit)
        {
            DataTable dt = SQLConnectionClass.Table(
                "SELECT kul_kod, kul_pw, kul_anahtar FROM KULLANICILAR WHERE kul_kod = @kod",
                new SqlParameter("@kod", kod));
            if (dt.Rows.Count != 1) throw new CryptographicException("Kullanıcı kaydı bulunamadı ya da birden çok.");
            // Giriş şifresi düz metin duruyorsa veritabanını okuyan herkes kasayı da açabilirdi: şifreleme boşa giderdi.
            if (!ParolaHash.HashMi(dt.Rows[0]["kul_pw"] as string))
                throw new CryptographicException("Giriş şifresi veritabanında düz metin duruyor, hash'e çevrilemedi. "
                    + "Önce SSMS'te sql\\02-kul_pw-genislet.sql betiğini çalıştırın.");
            dbKod = dt.Rows[0]["kul_kod"].ToString().TrimEnd();
            kayit = dt.Rows[0]["kul_anahtar"] as string; // NULL ise null
        }

        private static string Sar(byte[] veriAnahtari, string kod, string parola)
        {
            byte[] tuz = Rastgele(TuzBoyu);
            byte[] saran = Turet(parola, tuz, TekrarSayisi);
            return AnahtarOnek + TekrarSayisi.ToString(CultureInfo.InvariantCulture) + "$" + Convert.ToBase64String(tuz) + "$"
                + Paketle(saran, AnahtarOnek, kod, "anahtar", veriAnahtari);
        }

        private static byte[] SarmayiCoz(string kayit, string kod, string parola)
        {
            const string Mesaj = "Kasa anahtarı çözülemedi. Giriş şifresi veritabanından değiştirilmiş ya da anahtar bozulmuş olabilir. "
                + "Anahtarın üstüne yazılmadı.";

            string[] parcalar = (kayit ?? "").Split('$');
            int tekrar;
            if (parcalar.Length != 4 || parcalar[0] + "$" != AnahtarOnek
                || !int.TryParse(parcalar[1], NumberStyles.None, CultureInfo.InvariantCulture, out tekrar)
                || tekrar < TekrarSayisi || tekrar > EnFazlaTekrar)
                throw new CryptographicException(Mesaj);

            try
            {
                byte[] tuz = Convert.FromBase64String(parcalar[2]);
                if (tuz.Length != TuzBoyu) throw new CryptographicException(Mesaj);
                byte[] cozulen = Ayikla(Turet(parola, tuz, tekrar), AnahtarOnek, kod, "anahtar", parcalar[3]);
                if (cozulen.Length != AnahtarBoyu) throw new CryptographicException(Mesaj);
                return cozulen;
            }
            catch (FormatException)
            {
                throw new CryptographicException(Mesaj);
            }
            catch (CryptographicException)
            {
                throw new CryptographicException(Mesaj);
            }
        }

        // AES-256-CBC, sonra HMAC-SHA256 (encrypt-then-MAC). Sonuç: base64(iv|şifreli|mac)
        private static string Paketle(byte[] anahtar64, string onek, string kod, string alan, byte[] duz)
        {
            byte[] iv = Rastgele(IvBoyu); // her seferinde yeni: aynı metin farklı görünür
            byte[] sifreli;
            using (Aes aes = AesHazirla(anahtar64, iv))
            using (ICryptoTransform donusum = aes.CreateEncryptor())
            {
                sifreli = donusum.TransformFinalBlock(duz, 0, duz.Length);
            }
            byte[] mac = Mac(anahtar64, onek, kod, alan, iv, sifreli);

            byte[] paket = new byte[IvBoyu + sifreli.Length + MacBoyu];
            Buffer.BlockCopy(iv, 0, paket, 0, IvBoyu);
            Buffer.BlockCopy(sifreli, 0, paket, IvBoyu, sifreli.Length);
            Buffer.BlockCopy(mac, 0, paket, IvBoyu + sifreli.Length, MacBoyu);
            return Convert.ToBase64String(paket);
        }

        private static byte[] Ayikla(byte[] anahtar64, string onek, string kod, string alan, string metin)
        {
            byte[] paket;
            try
            {
                paket = Convert.FromBase64String(metin);
            }
            catch (FormatException)
            {
                throw Bozuk();
            }
            int uzunluk = paket.Length - IvBoyu - MacBoyu;
            if (uzunluk < BlokBoyu || uzunluk % BlokBoyu != 0) throw Bozuk();

            byte[] iv = new byte[IvBoyu], sifreli = new byte[uzunluk], mac = new byte[MacBoyu];
            Buffer.BlockCopy(paket, 0, iv, 0, IvBoyu);
            Buffer.BlockCopy(paket, IvBoyu, sifreli, 0, uzunluk);
            Buffer.BlockCopy(paket, IvBoyu + uzunluk, mac, 0, MacBoyu);

            // Önce MAC: doğrulanmayan veri hiç çözülmez.
            if (!ParolaHash.SabitZamanliEsit(mac, Mac(anahtar64, onek, kod, alan, iv, sifreli))) throw Bozuk();

            using (Aes aes = AesHazirla(anahtar64, iv))
            using (ICryptoTransform donusum = aes.CreateDecryptor())
            {
                return donusum.TransformFinalBlock(sifreli, 0, sifreli.Length);
            }
        }

        private static Aes AesHazirla(byte[] anahtar64, byte[] iv)
        {
            byte[] sifreleme = new byte[32];
            Buffer.BlockCopy(anahtar64, 0, sifreleme, 0, 32);
            Aes aes = Aes.Create();
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            aes.Key = sifreleme;
            aes.IV = iv;
            return aes;
        }

        // Her parçanın başına uzunluğu yazılır: "ab"+"c" ile "a"+"bc" aynı MAC'i üretemez.
        private static byte[] Mac(byte[] anahtar64, string onek, string kod, string alan, byte[] iv, byte[] sifreli)
        {
            byte[] macAnahtari = new byte[32];
            Buffer.BlockCopy(anahtar64, 32, macAnahtari, 0, 32);

            using (var akis = new MemoryStream())
            using (var yazici = new BinaryWriter(akis))
            using (var hmac = new HMACSHA256(macAnahtari))
            {
                foreach (byte[] parca in new[] { Encoding.UTF8.GetBytes(onek), Encoding.UTF8.GetBytes(kod), Encoding.UTF8.GetBytes(alan), iv, sifreli })
                {
                    yazici.Write(parca.Length);
                    yazici.Write(parca);
                }
                yazici.Flush();
                return hmac.ComputeHash(akis.ToArray());
            }
        }

        // PBKDF2'den 64 bayt istemek işi iki kez yaptırır ama saldırganı yavaşlatmaz.
        // Bu yüzden 32 bayt türetilir, AES ve HMAC anahtarları ondan ayrı etiketlerle üretilir.
        private static byte[] Turet(string parola, byte[] tuz, int tekrar)
        {
            byte[] sonuc = new byte[AnahtarBoyu];
            using (var kdf = new Rfc2898DeriveBytes(parola, tuz, tekrar, HashAlgorithmName.SHA256))
            using (var hmac = new HMACSHA256(kdf.GetBytes(32)))
            {
                Buffer.BlockCopy(hmac.ComputeHash(Encoding.UTF8.GetBytes("DiplPaswKeys kasa: sifreleme")), 0, sonuc, 0, 32);
                Buffer.BlockCopy(hmac.ComputeHash(Encoding.UTF8.GetBytes("DiplPaswKeys kasa: dogrulama")), 0, sonuc, 32, 32);
            }
            return sonuc;
        }

        private static byte[] Rastgele(int boy)
        {
            byte[] veri = new byte[boy];
            using (var rastgele = RandomNumberGenerator.Create())
            {
                rastgele.GetBytes(veri);
            }
            return veri;
        }

        // Şifrelemeden önce eklenmiş kayıtlar. Sahipsiz ve başka kullanıcıya ait kayıtlara dokunulmaz.
        private static void DuzMetinleriSifrele()
        {
            DataTable dt = SQLConnectionClass.Table(
                "SELECT sif_RECno, sif_kul_sifre, sif_notlar FROM SIFRELER WHERE sif_kul_kod = @kod",
                new SqlParameter("@kod", Sahip));

            foreach (DataRow satir in dt.Rows)
            {
                AlaniSifrele(satir, "sif_kul_sifre", SifreAlani);
                AlaniSifrele(satir, "sif_notlar", NotAlani);
            }
        }

        // sutun yalnız yukarıdaki sabit adlardır (kullanıcı verisi değil).
        private static void AlaniSifrele(DataRow satir, string sutun, string alan)
        {
            string eski = satir[sutun] as string;
            if (string.IsNullOrEmpty(eski) || eski.StartsWith(VeriOnek, StringComparison.Ordinal)) return;

            // Eski değer bayt bayt karşılaştırılır: arada değiştiyse üstüne yazılmaz.
            SQLConnectionClass.Command(
                "UPDATE SIFRELER SET " + sutun + " = @yeni WHERE sif_RECno = @no AND sif_kul_kod = @kod"
                + " AND CONVERT(VARBINARY(MAX), " + sutun + ") = CONVERT(VARBINARY(MAX), @eski)",
                new SqlParameter("@yeni", Sifrele(alan, eski)),
                new SqlParameter("@no", satir["sif_RECno"]),
                new SqlParameter("@kod", Sahip),
                new SqlParameter("@eski", eski));
        }
    }
}
