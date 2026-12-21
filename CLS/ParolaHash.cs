using System;
using System.Security.Cryptography;

namespace DiplPaswKeys.CLS
{
    // Giriş şifresi veritabanında düz metin durmaz; PBKDF2 ile hash'lenir.
    // Kayıt biçimi: PBKDF2-SHA256$tekrar$tuz(base64)$hash(base64)
    // Hash geri çevrilemez: girişte aynı tuzla yeniden hesaplanıp karşılaştırılır.
    public static class ParolaHash
    {
        private const string Onek = "PBKDF2-SHA256$";
        private const int TekrarSayisi = 600000;   // OWASP'ın PBKDF2-SHA256 için önerdiği değer
        private const int EnFazlaTekrar = 10000000; // bozuk/kötü niyetli kayıt uygulamayı kilitlemesin
        private const int TuzBoyu = 16;
        private const int HashBoyu = 32;

        // Hiçbir şifreyle eşleşmesi beklenmeyen kayıt; doğrulaması gerçek kayıtla aynı süreyi alır.
        internal static readonly string SahteKayit = Onek + TekrarSayisi + "$"
            + Convert.ToBase64String(new byte[TuzBoyu]) + "$" + Convert.ToBase64String(new byte[HashBoyu]);

        public static string Olustur(string parola)
        {
            byte[] tuz = new byte[TuzBoyu]; // her kullanıcıya rastgele tuz: aynı şifre farklı hash üretir
            using (var rastgele = RandomNumberGenerator.Create())
            {
                rastgele.GetBytes(tuz);
            }
            byte[] hash = Turet(parola, tuz, TekrarSayisi);
            return Onek + TekrarSayisi + "$" + Convert.ToBase64String(tuz) + "$" + Convert.ToBase64String(hash);
        }

        // Kayıt hash biçiminde mi? Değilse eski düz metin şifredir.
        public static bool HashMi(string kayit)
        {
            return kayit != null && kayit.StartsWith(Onek, StringComparison.Ordinal);
        }

        public static bool Dogrula(string parola, string kayit)
        {
            if (parola == null || !HashMi(kayit)) return false;

            string[] parcalar = kayit.TrimEnd(' ').Split('$'); // nchar sütunu sona boşluk ekleyebilir
            int tekrar;
            if (parcalar.Length != 4 || !int.TryParse(parcalar[1], out tekrar) || tekrar < 1 || tekrar > EnFazlaTekrar)
                return false;

            byte[] tuz, beklenen;
            try
            {
                tuz = Convert.FromBase64String(parcalar[2]);
                beklenen = Convert.FromBase64String(parcalar[3]);
            }
            catch (FormatException)
            {
                return false;
            }
            // Kısaltılmış hash kabul edilmez (boş hash her şifreyle eşleşirdi)
            if (tuz.Length != TuzBoyu || beklenen.Length != HashBoyu) return false;

            return SabitZamanliEsit(beklenen, Turet(parola, tuz, tekrar));
        }

        private static byte[] Turet(string parola, byte[] tuz, int tekrar)
        {
            using (var kdf = new Rfc2898DeriveBytes(parola, tuz, tekrar, HashAlgorithmName.SHA256))
            {
                return kdf.GetBytes(HashBoyu);
            }
        }

        // İlk farklı baytta durmaz; karşılaştırma süresinden hash tahmin edilemesin.
        internal static bool SabitZamanliEsit(byte[] a, byte[] b)
        {
            int fark = a.Length ^ b.Length;
            for (int i = 0; i < a.Length && i < b.Length; i++)
                fark |= a[i] ^ b[i];
            return fark == 0;
        }
    }
}
