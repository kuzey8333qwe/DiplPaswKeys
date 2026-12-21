using System;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;

namespace DiplPaswKeys.CLS
{
    public static class Giris
    {
        private const int EnFazlaYanlis = 5;
        private static readonly TimeSpan BeklemeSuresi = TimeSpan.FromSeconds(30);

        // Sayaç bellektedir. Saat sistem saatine bağlı değildir (saat geri/ileri alınınca etkilenmez);
        // testler yerine kendi saatini koyar.
        private static readonly Stopwatch sayac = Stopwatch.StartNew();
        internal static Func<TimeSpan> Saat = () => sayac.Elapsed;
        private static int yanlisSayisi;
        private static TimeSpan kilitBitis;

        // Art arda yanlış denemelerden sonra beklenmesi gereken süre; bekleme yoksa sıfır.
        public static TimeSpan KalanBekleme
        {
            get
            {
                TimeSpan kalan = kilitBitis - Saat();
                return kalan > TimeSpan.Zero ? kalan : TimeSpan.Zero;
            }
        }

        // Kod ve şifre doğruysa kullanıcının adını, değilse null döndürür.
        public static string Dene(string kod, string parola)
        {
            string kayitliKod;
            return Dene(kod, parola, out kayitliKod);
        }

        // kayitliKod: kullanıcının yazdığı değil veritabanındaki kod (oturumda bu kullanılır).
        public static string Dene(string kod, string parola, out string kayitliKod)
        {
            kayitliKod = null;
            if (KalanBekleme > TimeSpan.Zero) return null; // beklerken doğru şifre de denenmez

            string ad = Kontrol(kod, parola, out kayitliKod);
            if (ad != null)
            {
                yanlisSayisi = 0;
            }
            else if (++yanlisSayisi >= EnFazlaYanlis)
            {
                yanlisSayisi = 0;
                kilitBitis = Saat() + BeklemeSuresi;
            }
            return ad;
        }

        // Olmayan kullanıcıda da hash hesaplanır: cevap süresinden kullanıcı kodu anlaşılmasın.
        private static string Reddet(string parola)
        {
            ParolaHash.Dogrula(parola, ParolaHash.SahteKayit);
            return null;
        }

        private static string Kontrol(string kod, string parola, out string kayitliKod)
        {
            kayitliKod = null;
            if (string.IsNullOrEmpty(parola)) return null; // herkes için aynı: hiç bakılmaz

            // Şifre SQL'e gönderilmez: kullanıcı kodla bulunur, hash uygulamada karşılaştırılır.
            DataTable dt = SQLConnectionClass.Table(
                "SELECT kul_kod, kul_ad, kul_pw FROM KULLANICILAR WHERE kul_kod = @kod",
                new SqlParameter("@kod", kod));

            // Aynı koddan birden çok satır varsa kimin kayıtlarının açılacağı belirsizdir: giriş yok.
            if (dt.Rows.Count != 1) return Reddet(parola);

            DataRow satir = dt.Rows[0];
            string kayit = satir["kul_pw"] as string;
            if (string.IsNullOrEmpty(kayit)) return Reddet(parola);

            string dbKod = satir["kul_kod"].ToString().TrimEnd();
            if (ParolaHash.HashMi(kayit))
            {
                if (!ParolaHash.Dogrula(parola, kayit)) return null;
            }
            // Hash'ten önce eklenmiş kullanıcı: düz metinle karşılaştır, doğruysa hash'e çevir.
            else
            {
                if (!string.Equals(kayit.TrimEnd(' '), parola.TrimEnd(' '), StringComparison.Ordinal)) return Reddet(parola);
                HashEYukselt(dbKod, kayit, parola.TrimEnd(' '));
            }

            kayitliKod = dbKod;
            return satir["kul_ad"].ToString();
        }

        // Sütun dar kalmışsa (bkz. sql/02-kul_pw-genislet.sql) UPDATE hata verir;
        // hata burada bilerek yakalanır: eski şifre olduğu gibi kalır ve giriş yine çalışır.
        private static void HashEYukselt(string kod, string eskiKayit, string parola)
        {
            try
            {
                SQLConnectionClass.Command(
                    "UPDATE KULLANICILAR SET kul_pw = @yeni WHERE kul_kod = @kod AND kul_pw = @eski",
                    new SqlParameter("@yeni", ParolaHash.Olustur(parola)),
                    new SqlParameter("@kod", kod),
                    new SqlParameter("@eski", eskiKayit));
            }
            catch (SqlException ex)
            {
                Console.WriteLine("SQL Hatası: " + ex.Message);
            }
        }
    }
}
