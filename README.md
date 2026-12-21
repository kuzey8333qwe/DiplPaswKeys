# DiplPaswKeys

Kullanıcıların şifrelerini güvenli bir şekilde saklayabilecekleri bir şifre yönetim uygulaması geliştirmeyi amaçlayan proje (C#, Windows Forms, SQL Server).

## Bu projenin hikayesi

Bu uygulamayı 2024'te, Bilgisayar Programcılığı okurken yazdım. Hedefim basitti: şifreler bir yerde dursun; ekleyeyim, göreyim, sileyim. Ekranda çalışıyordu, bana da yetmişti.

2026'nın sonunda koda geri döndüm ve bu sefer "güvenli mi, gerçekten doğru mu çalışıyor?" diye sordum. Claude Code ile yaptığım incelemede cevap "hayır" çıktı:

- Uygulama SQL injection'a açıktı.
- Giriş şifresi veritabanında düz metin duruyordu.
- Yeni kayıt ekleyince uygulama onu 1 numara sanıyordu. Bir sonraki "Kaydet" ilk kaydın üstüne yazabilirdi.
- Veritabanı hata verse bile ekranda "başarılı" yazıyordu.

Bunları tek tek düzelttik, test ekledik ve ekranda denedik. En çok şunu öğrendim: bir şeyin çalışıyor görünmesi, doğru çalıştığı anlamına gelmiyor. Testler geçerken bile hata oradaydı, çünkü hiçbiri o yolu denemiyordu.

Sıradaki iş saklanan şifreleri şifrelemekti, o da yapıldı: kayıtlardaki şifre ve notlar artık veritabanında AES ile şifreli duruyor. Anahtar giriş şifrenize bağlı. **Giriş şifrenizi unutursanız (ya da SQL'den değiştirirseniz) kayıtlarınız geri getirilemez.** Site adı, adresi ve kullanıcı adı şifrelenmiyor. Sahibi belli olmayan eski kayıtlar ile henüz yeni sürümle giriş yapmamış kullanıcıların kayıtları da düz metin kalır. Bu uygulama bağımsız bir güvenlik denetiminden geçmedi.

Eski bir veritabanıyla kullanacaksanız önce **yedek alın**, sonra SSMS'te sırayla `sql/02-kul_pw-genislet.sql` ve `sql/03-kayit-sahibi-ve-sifreleme.sql` betiklerini çalıştırın. Eski yedeklerde (ve veritabanının günlük dosyasında) şifreler düz metin kalmış olabilir; onları da koruyun ya da silin.
