using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DiplPaswKeys
{
    internal static class Program
    {
        /// <summary>
        /// Uygulamanın ana girdi noktası.
        /// </summary>
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            try
            {
                CLS.SQLConnectionClass.Baglanti();
            }
            catch (SqlException ex)
            {
                MessageBox.Show("Veritabanına bağlanılamadı: " + ex.Message,
                    "Bağlantı hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;   // giriş ekranını açma, Main biter
            }

            Application.Run(new Login());
        }
    }
}
