using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Text;

namespace DiplPaswKeys.CLS
{
    public class SQLConnectionClass
    {
        // Bağlantı dizesi App.config'dedir (connectionStrings, ad: DiplPaswKeys); ilk bağlantıda okunur.
        private const string AyarAdi = "DiplPaswKeys";
        private static string SQLConnectionString;
        private static SqlConnection con = new SqlConnection();
        private static SqlDataAdapter da = new SqlDataAdapter();
        private static SqlCommand com = new SqlCommand();
        
        internal static string AyardanOku(ConnectionStringSettingsCollection ayarlar)
        {
            ConnectionStringSettings ayar = ayarlar[AyarAdi];
            if (ayar == null || string.IsNullOrWhiteSpace(ayar.ConnectionString))
                throw new ConfigurationErrorsException("Veritabanı bağlantı ayarı yok: programın yanındaki DiplPaswKeys.exe.config "
                    + "(projede App.config) dosyasının connectionStrings bölümüne \"" + AyarAdi + "\" adlı bağlantıyı ekleyin.");
            return ayar.ConnectionString;
        }

        public static void Baglanti()
        {
            if (SQLConnectionString == null) SQLConnectionString = AyardanOku(ConfigurationManager.ConnectionStrings);
            con = new SqlConnection(SQLConnectionString);
            if (con.State == System.Data.ConnectionState.Closed)
            {
                con.Open();
            }
        }

        // parameters: sorgudaki @ile başlayan değerler. Kullanıcıdan gelen veri sorgu metnine eklenmez, buradan gönderilir (SQL injection önlemi).
        public static object Command(string query, params SqlParameter[] parameters)
        {
            // SQL hatası burada yutulmaz: çağıran yakalar, böylece başarısız işlem "başarılı" görünmez.
            Baglanti(); // Bağlantıyı aç
            com.Connection = con;
            com.CommandText = query;
            com.Parameters.Clear(); // com tüm çağrılarda ortak; önceki sorgunun parametreleri kalmasın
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

        public static DataTable Table(string query, params SqlParameter[] parameters)
        {
            DataTable dt = new DataTable();
            com.Connection = con; // SqlCommand
            com.CommandText = query; // SqlCommand
            com.Parameters.Clear(); // com tüm çağrılarda ortak; önceki sorgunun parametreleri kalmasın
            if (parameters != null) com.Parameters.AddRange(parameters);
            da.SelectCommand = com; // // SqlCommand'ın bir select sorgusu olduğunu belirtiyoruz.
            da.Fill(dt);
            return dt;
        }
    }
}