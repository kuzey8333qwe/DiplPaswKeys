using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace DiplPaswKeys.MYMODELS
{
    public class SIFRELER
    {

        public class SIFRE
        {
            public int sif_RECno = 0;                            //başlarına static eklenince .dan sonra çıkmıyorlar bu yüzden statici kaldırdım.
            public string sif_site_adi = "";
            public string sif_site_url = "";
            public string sif_kul_adi_mail = "";
            public string sif_kul_sifre = "";
            public string sif_notlar = "";
        }
        // Kayıtların sahibi dışarıdan alınmaz: her sorgu oturumdaki kullanıcıyla sınırlıdır.
        private static SqlParameter Sahip()
        {
            string kod = CLS.Myglobals.Aktif_kullanici_kodu;
            if (string.IsNullOrEmpty(kod)) throw new InvalidOperationException("Oturum açılmadan kayıtlara erişilemez.");
            return new SqlParameter("@kod", kod);
        }

        public static DataTable SIFRE_Listele()
        {
            return CLS.SQLConnectionClass.Table("SELECT * FROM [dbo].[SIFRELER] WHERE sif_kul_kod = @kod", Sahip());
        }

        // Mesaj burada gösterilmez, sonucu ekran (Anaform) söyler.
        // Kayıt numarasını döndürür; güncellenecek kayıt bulunamazsa 0. SQL hatası çağırana fırlar.
        public static int SIFRE_Kaydet(SIFRE sif)
        {
            // Kullanıcıdan gelen değerler sorgu metnine eklenmez; @parametre olarak gönderilir (SQL injection önlemi).
            if (!string.Equals(CLS.Kasa.Sahip, CLS.Myglobals.Aktif_kullanici_kodu, StringComparison.Ordinal))
                throw new InvalidOperationException("Kasa bu kullanıcı için açık değil.");
            // Şifre ve not veritabanına yalnız şifreli gider.
            string kulSifre = CLS.Kasa.Sifrele(CLS.Kasa.SifreAlani, sif.sif_kul_sifre);
            string notlar = CLS.Kasa.Sifrele(CLS.Kasa.NotAlani, sif.sif_notlar);
            if (sif.sif_RECno == 0)
            {
                int recno = Convert.ToInt32(CLS.SQLConnectionClass.Command(""
            + "INSERT INTO [dbo].[SIFRELER]"
            + "       ([sif_site_adi]"
            + "       , [sif_site_url]"
            + "       , [sif_kul_adi_mail]"
            + "       , [sif_kul_sifre]"
            + "       , [sif_notlar]"
            + "       , [sif_kayit_tarih]"
            + "       , [sif_guncelleme_tarih]"
            + "       , [sif_kul_kod])"
            + " OUTPUT INSERTED.sif_RECno"
            + " VALUES"
            + "       (@site_adi"
            + "       , @site_url"
            + "       , @kul_adi_mail"
            + "       , @kul_sifre"
            + "       , @notlar"
            + "       , getdate()"
            + "       , getdate()"
            + "       , @kod)",
                    new SqlParameter("@site_adi", sif.sif_site_adi),
                    new SqlParameter("@site_url", sif.sif_site_url),
                    new SqlParameter("@kul_adi_mail", sif.sif_kul_adi_mail),
                    new SqlParameter("@kul_sifre", kulSifre),
                    new SqlParameter("@notlar", notlar),
                    Sahip()));

                return recno;

            }
            else
            {
                int etkilenen = Convert.ToInt32(CLS.SQLConnectionClass.Command(""
               + "UPDATE [dbo].[SIFRELER] SET"
               + "       [sif_site_adi]         = @site_adi"
               + "       , [sif_site_url]       = @site_url"
               + "       , [sif_kul_adi_mail]   = @kul_adi_mail"
               + "       , [sif_kul_sifre]      = @kul_sifre"
               + "       , [sif_notlar]         = @notlar"
               + "       , [sif_guncelleme_tarih] = getdate()"
               + " WHERE sif_RECno = @recno AND sif_kul_kod = @kod",
                    new SqlParameter("@site_adi", sif.sif_site_adi),
                    new SqlParameter("@site_url", sif.sif_site_url),
                    new SqlParameter("@kul_adi_mail", sif.sif_kul_adi_mail),
                    new SqlParameter("@kul_sifre", kulSifre),
                    new SqlParameter("@notlar", notlar),
                    new SqlParameter("@recno", sif.sif_RECno),
                    Sahip()));
                return etkilenen > 0 ? sif.sif_RECno : 0;
            }
        }
        // Kayıt gerçekten silindiyse true.
        public static bool SIFRE_Sil(int recno)
        {
            int etkilenen = Convert.ToInt32(CLS.SQLConnectionClass.Command(""
              + "DELETE FROM [dbo].[SIFRELER] WHERE sif_RECno = @recno AND sif_kul_kod = @kod",
                new SqlParameter("@recno", recno),
                Sahip()));
            return etkilenen > 0;
        }
    }
}
