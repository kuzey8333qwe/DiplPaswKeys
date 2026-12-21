using System;
using System.Data;
using System.Data.SqlClient;

namespace DiplPaswKeys.CLS
{
    public static class Giris
    {
        // Kod ve şifre doğruysa kullanıcının adını, değilse null döndürür.
        public static string Dene(string kod, string parola)
        {
            // Şifre SQL'e gönderilmez: kullanıcı kodla bulunur, hash uygulamada karşılaştırılır.
            DataTable dt = SQLConnectionClass.Table(
                "SELECT kul_ad, kul_pw FROM KULLANICILAR WHERE kul_kod = @kod",
                new SqlParameter("@kod", kod));

            foreach (DataRow satir in dt.Rows)
            {
                string kayit = satir["kul_pw"] as string;
                if (string.IsNullOrEmpty(kayit) || string.IsNullOrEmpty(parola)) continue;

                if (ParolaHash.HashMi(kayit))
                {
                    if (ParolaHash.Dogrula(parola, kayit)) return satir["kul_ad"].ToString();
                }
                // Hash'ten önce eklenmiş kullanıcı: düz metinle karşılaştır, doğruysa hash'e çevir.
                else if (string.Equals(kayit.TrimEnd(' '), parola.TrimEnd(' '), StringComparison.Ordinal))
                {
                    HashEYukselt(kod, kayit, parola.TrimEnd(' '));
                    return satir["kul_ad"].ToString();
                }
            }
            return null;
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
