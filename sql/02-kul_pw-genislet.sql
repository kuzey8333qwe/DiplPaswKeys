-- Güvenlik 2/6: hash metni yaklaşık 90 karakter; kul_pw sütunu buna sığmalı.
-- Uygulamayı yeni sürümle açmadan önce SSMS'te bir kez çalıştır.
-- Sütunun NULL/NOT NULL ayarı farklıysa son kelimeyi ona göre değiştir.
ALTER TABLE KULLANICILAR ALTER COLUMN kul_pw NVARCHAR(200) NOT NULL;
