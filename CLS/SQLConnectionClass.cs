using System;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;

namespace DiplPaswKeys.CLS
{
    public class SQLConnectionClass
    {
        // Bağlantı dizesi App.config'dedir (connectionStrings, ad: DiplPaswKeys); ilk bağlantıda okunur.
        private const string AyarAdi = "DiplPaswKeys";
        private static string SQLConnectionString;

        internal static string AyardanOku(ConnectionStringSettingsCollection ayarlar)
        {
            ConnectionStringSettings ayar = ayarlar[AyarAdi];
            if (ayar == null || string.IsNullOrWhiteSpace(ayar.ConnectionString))
                throw new ConfigurationErrorsException("Veritabanı bağlantı ayarı yok: programın yanındaki DiplPaswKeys.exe.config "
                    + "(projede App.config) dosyasının connectionStrings bölümüne \"" + AyarAdi + "\" adlı bağlantıyı ekleyin.");
            return ayar.ConnectionString;
        }

        // Açılışta "veritabanına ulaşılıyor mu" denemesi.
        public static void Baglanti()
        {
            using (Ac()) { }
        }

        // Açık bir bağlantı verir; çağıran using ile kapatır. Kapatılmayan bağlantılar havuzu doldurup programı kilitlerdi.
        private static SqlConnection Ac()
        {
            if (SQLConnectionString == null) SQLConnectionString = AyardanOku(ConfigurationManager.ConnectionStrings);
            SqlConnection con = new SqlConnection(SQLConnectionString);
            try
            {
                con.Open();
            }
            catch
            {
                con.Dispose();
                throw;
            }
            return con;
        }

        // parameters: sorgudaki @ile başlayan değerler. Kullanıcıdan gelen veri sorgu metnine eklenmez, buradan gönderilir (SQL injection önlemi).
        public static object Command(string query, params SqlParameter[] parameters)
        {
            // SQL hatası burada yutulmaz: çağıran yakalar, böylece başarısız işlem "başarılı" görünmez.
            using (SqlConnection con = Ac())
            using (SqlCommand com = new SqlCommand(query, con))
            {
                if (parameters != null) com.Parameters.AddRange(parameters);

                // Eğer sorgu bir veri çekme işlemi değilse ExecuteNonQuery kullanın.
                // "OUTPUT INSERTED" içeren INSERT değer döndürür: ExecuteNonQuery yeni kayıt numarasını değil satır sayısını (1) verirdi.
                if (!query.Contains("OUTPUT INSERTED")
                    && (query.TrimStart().StartsWith("INSERT") || query.TrimStart().StartsWith("UPDATE") || query.TrimStart().StartsWith("DELETE")))
                {
                    return com.ExecuteNonQuery(); // Bu komut, etkilenen satır sayısını döndürür
                }
                return com.ExecuteScalar(); // Tek bir değer döndürmesi beklenen sorgular için
            }
        }

        public static DataTable Table(string query, params SqlParameter[] parameters)
        {
            using (SqlConnection con = Ac())
            using (SqlCommand com = new SqlCommand(query, con))
            using (SqlDataAdapter da = new SqlDataAdapter(com)) // SqlCommand'ın bir select sorgusu olduğunu belirtiyoruz.
            {
                if (parameters != null) com.Parameters.AddRange(parameters);
                DataTable dt = new DataTable();
                da.Fill(dt);
                return dt;
            }
        }
    }
}