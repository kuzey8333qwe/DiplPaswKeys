using System;
using System.Collections.Generic;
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
        // Mesaj burada gösterilmez, sonucu ekran (Anaform) söyler.
        // Kayıt numarasını döndürür; güncellenecek kayıt bulunamazsa 0. SQL hatası çağırana fırlar.
        public static int SIFRE_Kaydet(SIFRE sif)
        {
            // Kullanıcıdan gelen değerler sorgu metnine eklenmez; @parametre olarak gönderilir (SQL injection önlemi).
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
            + "       , [sif_guncelleme_tarih])"
            + " OUTPUT INSERTED.sif_RECno"
            + " VALUES"
            + "       (@site_adi"
            + "       , @site_url"
            + "       , @kul_adi_mail"
            + "       , @kul_sifre"
            + "       , @notlar"
            + "       , getdate()"
            + "       , getdate())",
                    new SqlParameter("@site_adi", sif.sif_site_adi),
                    new SqlParameter("@site_url", sif.sif_site_url),
                    new SqlParameter("@kul_adi_mail", sif.sif_kul_adi_mail),
                    new SqlParameter("@kul_sifre", sif.sif_kul_sifre),
                    new SqlParameter("@notlar", sif.sif_notlar)));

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
               + " WHERE sif_RECno = @recno",
                    new SqlParameter("@site_adi", sif.sif_site_adi),
                    new SqlParameter("@site_url", sif.sif_site_url),
                    new SqlParameter("@kul_adi_mail", sif.sif_kul_adi_mail),
                    new SqlParameter("@kul_sifre", sif.sif_kul_sifre),
                    new SqlParameter("@notlar", sif.sif_notlar),
                    new SqlParameter("@recno", sif.sif_RECno)));
                return etkilenen > 0 ? sif.sif_RECno : 0;
            }
        }
        // Kayıt gerçekten silindiyse true.
        public static bool SIFRE_Sil(int recno)
        {
            int etkilenen = Convert.ToInt32(CLS.SQLConnectionClass.Command(""
              + "DELETE FROM [dbo].[SIFRELER] WHERE sif_RECno = @recno",
                new SqlParameter("@recno", recno)));
            return etkilenen > 0;
        }
    }
}
