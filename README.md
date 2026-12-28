# Studio Management API

Kırmızı Köşe adlı örnek dövüş kulübünün yönetim paneli için .NET 10 Web API'si. Yazılım Mimarisi (BPR219) projesi.

## Katkılarım

Başlangıç depoları: [API](https://github.com/goncakoprulu/studio-management-api), [UI](https://github.com/goncakoprulu/studio-management-starter)

- **Hazır gelen:** katman yapısı, listeler, üye ve oturum ekleme ile güncelleme, tek üyenin aidatı, eğitmen ücreti
- **Eklediğim:** bütün silmeler; salon, eğitmen ve ders türü ekleme ile güncelleme; oturum kayıtları ve bekleme listesi; aidat listesi ve toplu aidat; hafta kopyalama; tahsilat ve doluluk raporu; üye özeti; yoklama; eğitmen kazancı; ders süresi; üyede telefon, kayıt tarihi ve aylık aidat
- **Değiştirdiğim:** 409 yanıtları, salon ve eğitmen saat çakışması kuralı, CORS'ta `DELETE` izni

Projede yapay zekâ desteği kullanıldı.

## Mimari

`React → Controller → Service → Repository → PostgreSQL (Supabase)`

- **Controller:** isteği alır, yanıtı döndürür.
- **Service:** doğrulama ve iş kuralları. Örneğin `RoomService.DeleteRoom`, oturumu olan salonu silmez ve 409 döner.
- **Repository:** veriyi okur ve yazar. `Storage:Provider` ayarı bellek veya PostgreSQL'i seçer.

## Çalıştırma

[.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) gerekir.

```sh
dotnet run --launch-profile http
```

Swagger: <http://localhost:5050/swagger/index.html>. Supabase bağlanmadıysa veri bellekte durur, API kapanınca silinir.
Arayüzün çalıştırma adımları UI deposundadır.

## Supabase

1. **SQL Editor**'de sırayla çalıştırın: `database/01_schema.sql`, `02_seed.sql`, `03_features.sql`, `04_ek_ozellikler.sql`. İsteğe bağlı: `05_ornek_veri.sql` beş haftalık örnek program ekler; program eskiyince yeniden çalıştırılabilir.
2. Parola verin: `ALTER ROLE studio_backend PASSWORD '<parola>';`
3. **Connect** panelinden host ve portu alın. **Session pooler** kullanıcı adı: `studio_backend.<project-ref>`.
4. **Database Settings → SSL Configuration** bölümünden sertifikayı indirin (zorunlu).
5. Bağlantıyı kaydedin. Parola projeye değil, `user-secrets` içine yazılır:

```sh
dotnet user-secrets set "ConnectionStrings:StudioDatabase" "Host=<host>;Port=<port>;Database=postgres;Username=<kullanici>;Password=<parola>;SSL Mode=VerifyFull;Root Certificate=<sertifika-yolu>;Maximum Pool Size=10"
dotnet user-secrets set "Storage:Provider" "Postgres"
```

**Tablolar (`studio` şeması):** `rooms`, `trainers`, `lesson_types`, `members`, `sessions` (salon, eğitmen, ders türü),
`enrollments` (üye, ders türü), `membership_dues` (üye), `session_registrations` (oturum, üye). Parantez içi bağlı tablolardır.

## API

48 işlemin tamamı Swagger'dadır.

| Adres | İşlemler |
|---|---|
| `/api/rooms`, `/api/trainers`, `/api/lesson-types` | Listeleme, ekleme, güncelleme, silme; eğitmen ücreti |
| `/api/members` | Üye CRUD, üye özeti, ders türleri, aidatlar, toplu aidat |
| `/api/sessions` | Oturum CRUD, üye kaydı, yoklama, hafta kopyalama |
| `/api/reports`, `/api/dashboard` | Tahsilat, doluluk, eğitmen kazancı, özet sayılar |

Kodlar: 200 başarılı, 201 eklendi, 204 silindi, 400 geçersiz giriş, 404 kayıt yok, 409 çakışma, 503 veritabanı yok.

Test: API bellek modunda çalışırken ikinci terminalde aşağıdaki komutu verin. Betik kayıt ekleyip sildiği için Supabase bağlıyken çalıştırmayın.

```sh
powershell -ExecutionPolicy Bypass -File scripts/verify-api.ps1
```
