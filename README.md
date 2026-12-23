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

## Kurulum

Gerekenler: Windows, Visual Studio (.NET Framework 4.7.2) ve SQL Server Express.

1. SSMS'te `sql/schema.sql` dosyasını çalıştırın: `Dipp_pass_keys` veritabanı ve iki tablo oluşur.
2. İlk kullanıcıyı ekleyin (uygulamada kayıt ekranı yok). Şifreyi kendiniz seçin:

   ```sql
   USE Dipp_pass_keys;
   INSERT INTO KULLANICILAR (kul_kod, kul_ad, kul_pw) VALUES (N'kod', N'Adınız', N'guclu-bir-sifre');
   ```

   Şifre ilk girişe kadar düz metin durur, ilk girişte hash'e çevrilir. Komutu kaydetmeyin, hemen giriş yapın.
3. SQL Server adınız `.\SQLEXPRESS` değilse yalnız `App.config`'deki bağlantı dizesini değiştirin.
4. Projeyi Visual Studio'da açıp çalıştırın. Giriş ekranında Enter giriş yapar, Esc kapatır; site adı boş olan kayıt kaydedilmez.

Testler: `powershell -ExecutionPolicy Bypass -File tests\calistir.ps1` (SQL Server LocalDB ister, gerçek veritabanına dokunmaz; test grupları aynı anda çalışır).

## Güvenlik

**Yapılanlar**

- Tüm sorgular parametreli (SQL injection önlemi).
- Giriş şifresi PBKDF2-SHA256 ile (600.000 tekrar, kullanıcıya özel tuz) hash'lenir.
- Kayıtlı şifre ve notlar AES-256-CBC ile şifrelenir, HMAC-SHA256 ile değiştirilmediği doğrulanır. Veri anahtarı rastgeledir ve giriş şifresinden türetilen anahtarla sarılı saklanır.
- Her kullanıcı uygulamada yalnız kendi kayıtlarını görür.
- Art arda 5 yanlış girişte 30 saniye beklenir.

**Sınırlar (bilerek söylüyorum)**

- Uygulama veritabanına doğrudan bağlanır: veritabanına erişen biri kayıtları silebilir, giriş tablosunu değiştirebilir ve site adlarını okuyabilir. Kullanıcıların birbirinden ayrılması uygulama içindedir; şifreli alanları ise giriş şifresi olmadan çözemez.
- Yanlış giriş sayacı bellektedir, programı kapatıp açınca sıfırlanır.
- Kullanıcı ekleme ve şifre değiştirme ekranı yok. Şifreyi SQL'den değiştirmek o kullanıcının kayıtlarını okunamaz hale getirir.
- Açık bir oturumda anahtar ve çözülen şifreler bilgisayarın belleğindedir; bilgisayardaki zararlı bir yazılıma karşı koruma sağlamaz.
- Bağımsız bir güvenlik denetiminden geçmedi.
