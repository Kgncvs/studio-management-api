# StudioManagement — Yazılım Mimarisi

## Proje konusu ve kısa özet

Kırmızı Köşe adlı örnek bir dövüş kulübünün yönetim paneli (proje adı: Studio Management). Salonlar, eğitmenler, ders türleri,
üyeler, ders programı, oturuma katılım, aidatlar ve tahsilat raporu tek yerden
yönetilir. Bu klasör projenin controller tabanlı .NET 10 Web API'sidir;
React arayüzü ayrı klasördedir. Tek C# projesi: `StudioManagement.csproj`.

İzmir Tınaztepe Üniversitesi dersi için verilen başlangıç API'si üzerine yapıldı.

## Hazır gelenler, değiştirdiklerim, eklediklerim

Başlangıç API'si: <https://github.com/goncakoprulu/studio-management-api>.
Başlangıç arayüzü: <https://github.com/goncakoprulu/studio-management-starter>.

**Hazır gelenler**

- Controller → Service → Repository katmanları, Memory ve PostgreSQL seçimi
- 21 işlem: özet, listeler, üye ve oturum ekleme / güncelleme, üyenin dersleri,
  aylık aidat, dönem ödemesi, eğitmen ücreti
- `01_schema.sql`, `02_seed.sql`, Swagger, CORS, public demo sınırı, test betikleri

**Değiştirdiklerim**

- Üye yanıtına `monthlyFee`, aidat yanıtına `paidOn`, oturum yanıtına `capacity` ve `memberCount`
- `getSessions` için isteğe bağlı `endDate` (tarih aralığı)
- `SessionService`: her oturum için ayrı sorgu yerine, bağlı kayıtlar liste başına bir kez okunur
- `SessionService`: aynı salon veya eğitmen aynı tarih ve saatte ikinci oturuma yazılamaz (409)
- `ApiExceptionFilter`: çakışmalar için 409; CORS: `DELETE` izni
- `ApiExceptionFilter`: veritabanı hatasının nedeni API terminaline yazılır, istemci genel mesaj görür
- Swagger her işlemin döndürebildiği HTTP kodlarını gösterir (`SwaggerResponseFilter`)
- `02_seed.sql`: 03 dosyasından sonra da tekrar çalıştırılabilir

**Eklediklerim**

- Salon, eğitmen ve ders türü için tek kayıt okuma, ekleme, güncelleme, silme
- Üye, oturum ve aidat silme; aidat listesi ve yeni aidat kaydı
- Salon kapasitesi, oturuma üye kaydı ve bekleme listesi (`SessionMemberService`)
- Tahsilat raporu (`ReportsController`, `ReportService`)
- Doluluk raporu: salon ve ders türüne göre dolu yer, bekleyen ve oran (`getOccupancyReport`)
- Üye özeti: dersler, gelecek oturumlar ve aidatlar tek istekte (`MemberSummaryService`)
- Toplu aidat açma (`createPeriodDues`) ve haftalık programı kopyalama (`copyWeek`)
- `database/03_features.sql` ve test betiklerindeki yeni kontroller

Toplam 46 işlem vardır; 25'i yenidir. Projede yapay zekâ desteği kullanıldı.

## Alınan kararlar

- **Salon silme nerede engellenir?** Kural `RoomService.DeleteRoom` içindedir:
  oturum varsa silmez, 409 ve kaç oturum olduğunu söyleyen mesaj döner.
  Veritabanındaki yabancı anahtar (FK) ikinci korumadır. Servis kontrolüyle silme
  arasında başka biri oturum eklerse FK silmeyi reddeder. Servis anlaşılır mesaj
  için, FK aynı anda gelen istekler için gereklidir.
- **Toplamlar neden SQL'de?** `SUM` ve `COUNT` verinin yanında çalışır; API'ye bütün
  aidat satırları değil, tek satırlık sonuç gelir. `WHERE` yalnızca bekleyenleri ve seçilen
  hafta ile ayı seçer; tablo büyüyünce iki kısmi indeks kullanılır. Rapor ödeme gününe (`paid_on`)
  bakar, çünkü Kasım aidatı Aralık'ta ödenebilir.
- **Bekleme listesi neden saklanmaz?** Kayıt sırası ve kapasiteden hesaplanır: ilk
  `capacity` kişi derste, sonrakiler beklemededir. Biri çıkınca sıradaki kendiliğinden
  öne geçer; ayrıca güncellenip yanlış kalabilecek bir alan yoktur.
- **Ödenmiş aidat neden üye silmeyi engeller?** Üyeyle birlikte silinseydi geçmiş
  tahsilat toplamı değişirdi. Ödenmemiş aidat tahsilat olmadığı için üyeyle silinir.
- **Ödeme günü:** kayıt ödendi yapılınca o gün yazılır. Ödenmiş kaydın tutarı
  düzeltilirse ilk ödeme günü korunur.
- **Saat çakışması:** oturumun süresi tutulmadığı için yalnızca aynı başlangıç saati
  çakışma sayılır. Kural `SessionService.ValidateAndMap` içindedir; aynı anda gelen iki
  isteği `03_features.sql` içindeki benzersiz (`UNIQUE`) indeksler durdurur.
- **Toplu işlemler neden tek SQL komutu?** Üyeleri tek tek okuyup yazmak hem yavaştır hem yarıda
  kalabilir. `INSERT ... SELECT ... ON CONFLICT DO NOTHING` ya bütünüyle çalışır ya hiç çalışmaz.
  Kaydı olan üyeyi birincil anahtar, dolu saati `UNIQUE` indeksler atlatır; işlem tekrarlanırsa
  çift kayıt oluşmaz. Atlananların sayısı yanıtta döner.
- **Doluluk oranı:** bekleyenler dolu yer sayılmaz, bu yüzden oran %100'ü geçmez; ayrı alanda gösterilir.
- **Ad tekrarı:** salon ve ders türünde 409, eğitmen ve üyede serbesttir; iki kişi
  aynı adı taşıyabilir. Bu yüzden silme ada göre değil, kimliğe göre yapılır.

## Sunum: bir silme isteği arayüzden veritabanına

Örnek: içinde oturum olan Ring Salonu'nu silmek.

1. **Arayüz:** silme onaylanınca `DELETE /api/rooms/deleteRoom/1` gönderilir.
2. **`RoomsController.Delete`:** yalnızca isteği alır, `service.DeleteRoom(id)` çağırır,
   başarılıysa 204 döner.
3. **`RoomService.DeleteRoom`:** salon yoksa 404. `CountSessionsByRoom` sonucu 0'dan
   büyükse `ConflictException` fırlatır ve silme hiç çağrılmaz.
4. **`ApiExceptionFilter`:** bu hatayı 409 ve Türkçe `detail` mesajına çevirir.
5. Oturumları başka salona taşıyın (`updateSession`) ve yeniden silin. Bu kez
   **`PostgresStudioRepository.DeleteRoom`** `DELETE FROM studio.rooms WHERE id = @id`
   komutunu çalıştırır; satır silinir, yanıt 204 olur.

Üye silmede repository dört komutu tek transaction içinde yürütür: ders kayıtları,
katılımlar, ödenmemiş aidatlar, en son üye. Biri hata verirse hepsi geri alınır.
Gösterim için aynı adlı iki üye ekleyip birini silin; diğeri kayıtlarıyla kalır.

## Çalıştırma

Ön koşul: [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).
İlk çalıştırmada NuGet paketlerini indirmek için internet gerekir. Docker gerekmez.
API ayar yapılmadan bellekteki örnek veriyle açılır. Kalıcı veri için aşağıdaki
[Supabase kurulumunu](#supabase-postgresql-kurulumu) yapın.

ZIP'i çıkarın ve `StudioManagement.csproj` dosyasının bulunduğu klasörde terminal açın.
Mac / VS Code terminali ve Windows / PowerShell için komutlar aynıdır:

```sh
dotnet restore --locked-mode
dotnet build --no-restore
dotnet run --no-build --launch-profile http
```

API: **http://localhost:5050** — Swagger: **http://localhost:5050/swagger/index.html**.
Terminalde çalışan API'yi `Ctrl+C` ile durdurun. VS Code'da klasörü açıp terminali
kullanabilirsiniz. Windows Visual Studio'da .NET 10 destekleyen sürümle
`StudioManagement.csproj` dosyasını açın, `http` profilini seçip çalıştırın.
Swagger yalnızca `Development` ortamında açıktır; `http` profili bu ortamı ayarlar.
Yerel örnek HTTP kullanır, HTTPS sertifikası kurulumu gerektirmez.

## Derste izlenecek istek

Swagger'da `GET /api/dashboard/getDashboardSummary` → **Try it out** → **Execute** →
**Response body** alanını okuyun:

```json
{"rooms":3,"members":12,"trainers":4}
```

1. `Controllers/DashboardController.cs` → `GetSummary()`: HTTP isteğini alır,
   servisi çağırır ve `Ok(...)` ile 200 döndürür.
2. `Services/DashboardService.cs` → `GetSummary()`: repository'den gelen
   koleksiyonların `Count` değerlerini hesaplar.
3. `Repositories/IStudioRepository.cs` → `GetRooms()`, `GetMembers()`,
   `GetTrainers()`: veri erişim sözleşmesidir.
4. Çalışan repository: varsayılan `Repositories/MockStudioRepository.cs`
   koleksiyonları; Postgres seçildiğinde `Repositories/PostgresStudioRepository.cs`
   aynı metotlarla `studio` şemasındaki tabloları okur.
5. `DTOs/DashboardSummaryDto.cs`: servis bu DTO'yu oluşturur; controller'ın
   yanıtı ASP.NET Core tarafından camelCase JSON'a çevrilir.

### Bir endpoint'in dosyasını nasıl bulursunuz?

Önce Swagger'da metodu ve adresi bulun. `Controllers/` altında ilgili
`[Route]` satırını açın ve controller'ın kurucusunda adı yazan servise geçin.
İş kuralını servis, veriyi okuma ve yazmayı repository üstlenir.

| Alan | HTTP giriş noktası | İş kuralının dosyası |
|---|---|---|
| Özet kartları | `DashboardController.cs` | `DashboardService.cs` |
| Salonlar ve kapasite | `RoomsController.cs` | `RoomService.cs` |
| Eğitmenler ve saatlik ücret | `TrainersController.cs` | `TrainerService.cs` |
| Ders türleri | `LessonTypesController.cs` | `LessonTypeService.cs` |
| Ders programı | `SessionsController.cs` | `SessionService.cs` |
| Oturuma katılım ve bekleme listesi | `SessionsController.cs` | `SessionMemberService.cs` |
| Üye listesi ve üye adı | `MembersController.cs` | `MemberService.cs` |
| Üyenin ders seçimleri | `MembersController.cs` | `MemberLessonService.cs` |
| Aylık aidat, dönem ödemesi ve aidat listesi | `MembersController.cs` | `MembershipFeeService.cs` |
| Üye özeti | `MembersController.cs` | `MemberSummaryService.cs` |
| Tahsilat ve doluluk raporu | `ReportsController.cs` | `ReportService.cs` |

Örneğin `PUT /api/trainers/updateTrainerFee/1` için
`TrainersController.UpdateFee → TrainerService.UpdateTrainerFee →
IStudioRepository.UpdateTrainerFee` yolunu izleyin. Ücretin geçerli olup olmadığını
servis kontrol eder; çalışan repository tutarı kaydeder.

Controller dosyaları `Controllers/`, tabloda adı geçen servisler `Services/`
altındadır. `Repositories/IStudioRepository.cs` ortak veri erişim sözleşmesidir:
`MockStudioRepository.cs` bellekle, `PostgresStudioRepository.cs` PostgreSQL'le
çalışır. `Models/` veri kayıtlarını, `DTOs/` JSON istek ve yanıt sözleşmelerini
tutar. `Program.cs` servisleri ve çalışan repository'yi bağlar, CORS'u ve public
demo sınırını ayarlar.

`Program.cs`, `Storage:Provider` ayarına göre repository'yi kaydeder.
Bellek repository'si `Singleton` olduğu için tüm HTTP istekleri aynı veriyi görür;
servisler `Scoped` olduğu için her istekte oluşturulur. Üye ekleyince özetin
üye sayısı da artar; sayılar sabit JSON değildir.

`GET /api/sessions/getTodaySessions` başlangıç yanıtı:

```json
[
  {"id":1,"time":"17.00","lesson":"Boks","room":"Ring Salonu","trainer":"Ece"},
  {"id":2,"time":"18.00","lesson":"Jiu Jitsu","room":"Tatami Salonu","trainer":"Deniz"}
]
```

`SessionService.GetToday()` tarihi her istekte `StudioClock.Today` üzerinden
İzmir'in saat dilimi olan `Europe/Istanbul` ile bulur. Saat alanı `HH.mm`
biçiminde metindir. Ders türü (`LessonType`), tarih/saat ve seçim kimliklerini
tutan oturumdan (`Session`) ayrıdır. Model veri yapısını, DTO JSON sözleşmesini
temsil eder. C# `record` ifadeleri değiştirilemez veri kayıtlarıdır;
`with` bir kaydın değiştirilmiş kopyasını oluşturur.

## UI → API eşlemesi

React’in Network panelinde isteğin amacı URL’den okunur: örneğin `getMembers`
üye listesini getirir, `updateMember/13` 13 numaralı üyeyi günceller. Aşağıdaki
açıklayıcı yollar API’nin tek geçerli yollarıdır; eski kısa yollar kaldırıldı.
POST yanıtındaki `Location`, kaydın açıklayıcı GET yolunu gösterir.

Tablodaki JSON yanıt örneğidir; listeler kısaltılmıştır. `{id}` sayıdır,
`{period}` `yyyy-MM` biçimindedir. Tutarlar TRY, eğitmen ücreti saatliktir.

| UI ekranı | HTTP metodu / route | Service metodu | Örnek yanıt JSON |
|---|---|---|---|
| HomePage kartları | GET `/api/dashboard/getDashboardSummary` | DashboardService.GetSummary | `{"rooms":3,"members":12,"trainers":4}` |
| ScheduleTable | GET `/api/sessions/getTodaySessions` | SessionService.GetToday | `[{"id":1,"time":"17.00","lesson":"Boks","room":"Ring Salonu","trainer":"Ece"}]` |
| Salonlar / oturum seçimi | GET `/api/rooms/getRooms` | RoomService.GetRooms | `[{"id":1,"name":"Ring Salonu","capacity":3}]` |
| Salon detayı / kaydet / sil | GET `/api/rooms/getRoomById/{id}`, POST `/api/rooms/createRoom`, PUT `/api/rooms/updateRoom/{id}`, DELETE `/api/rooms/deleteRoom/{id}` | RoomService.GetById / Create / Update / DeleteRoom | `{"id":4,"name":"Salon 4","capacity":10}` |
| Eğitmenler / oturum seçimi | GET `/api/trainers/getTrainers` | TrainerService.GetTrainers | `[{"id":1,"name":"Ece"}]` |
| Eğitmen detayı / kaydet / sil | GET `/api/trainers/getTrainerById/{id}`, POST `/api/trainers/createTrainer`, PUT `/api/trainers/updateTrainer/{id}`, DELETE `/api/trainers/deleteTrainer/{id}` | TrainerService.GetById / Create / Update / DeleteTrainer | `{"id":5,"name":"Derin"}` |
| Eğitmen ücreti | GET `/api/trainers/getTrainerFee/{id}`, PUT `/api/trainers/updateTrainerFee/{id}` | TrainerService.GetTrainerFee / UpdateTrainerFee | `{"trainerId":1,"hourlyFee":600,"currency":"TRY"}` |
| Ders türü seçimi | GET `/api/lesson-types/getLessonTypes` | LessonTypeService.GetLessonTypes | `[{"id":1,"name":"Boks"}]` |
| Ders türü detayı / kaydet / sil | GET `/api/lesson-types/getLessonTypeById/{id}`, POST `/api/lesson-types/createLessonType`, PUT `/api/lesson-types/updateLessonType/{id}`, DELETE `/api/lesson-types/deleteLessonType/{id}` | LessonTypeService.GetById / Create / Update / DeleteLessonType | `{"id":4,"name":"Kick Boks"}` |
| Ders Programı | GET `/api/sessions/getSessions?date=2026-12-03&endDate=2026-12-09&roomId=1` | SessionService.GetSessions | `[{"id":1,"date":"2026-12-03","time":"17.00","lessonTypeId":1,"lesson":"Boks","roomId":1,"room":"Ring Salonu","trainerId":1,"trainer":"Ece","capacity":3,"memberCount":4}]` |
| Oturum detayı / kaydet / sil | GET `/api/sessions/getSessionById/{id}`, PUT `/api/sessions/updateSession/{id}`, POST `/api/sessions/createSession`, DELETE `/api/sessions/deleteSession/{id}` | SessionService.GetById / Update / Create / Delete | `{"id":5,"date":"2026-12-03","time":"19.00","lessonTypeId":1,"lesson":"Boks","roomId":1,"room":"Ring Salonu","trainerId":1,"trainer":"Ece","capacity":3,"memberCount":0}` |
| Oturumun üyeleri | GET `/api/sessions/getSessionMembers/{id}`, POST `/api/sessions/addSessionMember/{id}`, DELETE `/api/sessions/removeSessionMember/{id}/{memberId}` | SessionMemberService.GetMembers / AddMember / RemoveMember | `{"sessionId":1,"capacity":3,"members":[{"memberId":1,"name":"Selin Aydın","isWaiting":false}]}` |
| Üyeler | GET `/api/members/getMembers` | MemberService.GetMembers | `[{"id":1,"name":"Selin Aydın","monthlyFee":1800}]` |
| Üye detayı / kaydet / sil | GET `/api/members/getMemberById/{id}`, PUT `/api/members/updateMember/{id}`, POST `/api/members/createMember`, DELETE `/api/members/deleteMember/{id}` | MemberService.GetById / Update / Create / DeleteMember | `{"id":13,"name":"Kurgusal Üye","monthlyFee":0}` |
| Üyenin dersleri | GET `/api/members/getMemberLessons/{id}`, PUT `/api/members/updateMemberLessons/{id}` | MemberLessonService.GetLessons / UpdateLessons | `{"memberId":1,"lessons":[{"id":1,"name":"Boks"}]}` |
| Aylık aidat tanımı | GET `/api/members/getMemberMonthlyFee/{id}`, PUT `/api/members/updateMemberMonthlyFee/{id}` | MembershipFeeService.GetMonthlyFee / UpdateMonthlyFee | `{"memberId":1,"monthlyFee":1800,"currency":"TRY"}` |
| Dönem ödeme durumu | GET `/api/members/getMemberDue/{id}/{period}`, PUT `/api/members/updateMemberDue/{id}/{period}`, POST `/api/members/createMemberDue/{id}`, DELETE `/api/members/deleteMemberDue/{id}/{period}` | MembershipFeeService.GetDue / UpdateDue / CreateDue / DeleteDue | `{"memberId":1,"period":"2026-12","amount":1800,"isPaid":true,"isRecorded":true,"currency":"TRY","paidOn":"2026-12-20"}` |
| Aidat listesi | GET `/api/members/getDues?period=2026-12&isPaid=false` | MembershipFeeService.GetDues | `[{"memberId":2,"memberName":"Merve Kılıç","period":"2026-12","amount":1800,"isPaid":false,"paidOn":null}]` |
| Raporlar | GET `/api/reports/getCollectionReport?date=2026-12-20` | ReportService.GetCollectionReport | `{"date":"2026-12-20","week":{"start":"2026-12-14","end":"2026-12-20","total":1800,"count":1},"month":{…},"pending":{"total":5400,"count":3},"trend":[…],"payments":[…],"pendingDues":[…],"currency":"TRY"}` |
| Üye profili | GET `/api/members/getMemberSummary/{id}` | MemberSummaryService.GetSummary | `{"id":4,"name":"Elif Yıldız","monthlyFee":1800,"lessons":[{"id":1,"name":"Boks"}],"upcomingSessions":[{"sessionId":1,"date":"2026-12-23","time":"17.00","lesson":"Boks","room":"Ring Salonu","trainer":"Ece","isWaiting":true}],"paidTotal":0,"pendingTotal":1800,"pendingCount":1,"dues":[…],"currency":"TRY"}` |
| Tüm üyelere aidat aç | POST `/api/members/createPeriodDues` | MembershipFeeService.CreatePeriodDues | `{"period":"2027-01","created":12,"createdTotal":21600,"alreadyRecorded":0,"withoutFee":0,"currency":"TRY"}` |
| Haftayı kopyala | POST `/api/sessions/copyWeek` | SessionService.CopyWeek | `{"sourceStart":"2026-12-21","targetStart":"2026-12-28","copied":4,"skipped":0}` |
| Doluluk raporu | GET `/api/reports/getOccupancyReport?date=2026-12-21&endDate=2026-12-27` | ReportService.GetOccupancyReport | `{"start":"2026-12-21","end":"2026-12-27","total":{"name":"Toplam","sessions":4,"capacity":26,"seated":5,"waiting":1,"rate":19},"rooms":[…],"lessons":[…]}` |

Tarih ve salon filtreleri isteğe bağlıdır; beraber kullanılırsa iki koşul da
uygulanır. `date` İzmir yerel günüdür; UTC zaman damgası değildir.
`endDate` yalnızca `date` ile kullanılır; iki gün de dahil en fazla 62 gündür.
Doluluk raporu tarih verilmezse bu haftayı gösterir.
POST işlemleri 201 ve okunabilir kaydın `Location` başlığını (iki toplu işlem tek kayıt oluşturmadığı için 200 ve özet); PUT işlemleri
200 ve güncel DTO'yu; DELETE işlemleri gövdesiz 204 döndürür.

Silmeyi engelleyen durumlar (409):

| Silinen | Engel | Birlikte silinenler |
|---|---|---|
| Salon, eğitmen | Bağlı oturum | — |
| Ders türü | Bağlı oturum veya üye ders kaydı | — |
| Oturum | — | Yalnızca o oturumun katılım kayıtları |
| Üye | Ödenmiş aidat | Ders kayıtları, katılımlar, ödenmemiş aidatlar |

Swagger'ın **Request body** alanında kullanılabilecek yazma örnekleri:

| İşlem | Gönderilecek JSON |
|---|---|
| Oturum POST / PUT | `{"date":"2026-12-03","time":"19.00","lessonTypeId":1,"roomId":1,"trainerId":1}` |
| Üye POST / PUT | `{"name":"Kurgusal Üye"}` |
| Üyenin derslerini PUT | `{"lessonTypeIds":[1,3]}` |
| Aylık aidatı PUT | `{"monthlyFee":2200}` |
| Dönem ödemesini PUT | `{"amount":2200,"isPaid":true}` |
| Yeni aidat kaydı POST (tutar yoksa aylık aidat) | `{"period":"2026-12","amount":2200,"isPaid":false}` |
| Salon POST / PUT | `{"name":"Salon 4","capacity":10}` |
| Eğitmen POST | `{"name":"Derin","hourlyFee":600}` |
| Eğitmen PUT | `{"name":"Derin"}` |
| Ders türü POST / PUT | `{"name":"Kick Boks"}` |
| Oturuma üye ekleme POST | `{"memberId":7}` |
| Tüm üyelere aidat aç POST | `{"period":"2027-01"}` |
| Haftayı kopyala POST (haftaların herhangi bir günü) | `{"sourceDate":"2026-12-21","targetDate":"2026-12-28"}` |
| Eğitmen ücretini PUT | `{"hourlyFee":650}` |

Örnek oturum tarihini bugüne uyarlayın. PUT gönderdiğiniz alanları tamamen
değiştirir; derslerde `[]` tüm kayıtları kaldırır. Üyenin dersleri ders türü
kayıtlarıdır; belirli bir oturuma katılım `addSessionMember` ile ayrıca kaydedilir. Yeni üyenin aidatı
0, ders listesi boştur. Aylık aidat tanımı ödeme kaydı oluşturmaz. Bir dönem
henüz kaydedilmediyse GET, aylık tutarı öneri olarak `isPaid:false` ve
`isRecorded:false` ile döndürür. Dönem PUT işlemi tutarı ve ödeme durumunu
kaydeder. Sonraki aylık ücret değişiklikleri kayıtlı dönemleri değiştirmez.

## React bağlantısı

React arayüzü ayrı `studio-management-ui` deposundadır. Vite varsayılan adresi
`http://localhost:5173`, `appsettings.json` → `Cors:AllowedOrigins` içinde izinlidir.
Başka bir yerel port kullanıyorsanız yalnızca o origin'i ekleyip API'yi yeniden
başlatın. `127.0.0.1` ile `localhost` farklı origin'lerdir.

```js
const apiUrl = (import.meta.env.VITE_API_URL || "http://localhost:5050").replace(/\/$/, "");
const response = await fetch(`${apiUrl}/api/dashboard/getDashboardSummary`);
if (!response.ok) throw new Error("Özet alınamadı");
const summary = await response.json(); // summary.rooms, summary.members, summary.trainers

const sessionsResponse = await fetch(`${apiUrl}/api/sessions/getTodaySessions`);
if (!sessionsResponse.ok) throw new Error("Oturumlar alınamadı");
const sessions = await sessionsResponse.json(); // id, time, lesson, room, trainer
```

React Oda kartı doğrudan **`summary.rooms`** okur:
`<div>Oda: {summary.rooms}</div>`. Başlangıçta `3` görünür. Tablo satırları
`session.id`, `session.time`, `session.lesson`, `session.room`, `session.trainer`
alanlarını kullanır; `roomCount` veya `trainerName` gibi alanlar yoktur.

`Toolbar` içindeki `studio.name` yerel kalır. Sidebar, DashboardLayout ve
AppFooter için endpoint yoktur. Raporlar ekranı `getCollectionReport` kullanır.

## Örnek veri ve kalıcılık

Veriyi `Repositories/MockStudioRepository.cs` içinde değiştirin. Üç salon,
dört eğitmen, on iki kurgusal üye, üç ders türü, ders kayıtları, ödenmiş /
ödenmemiş aidatlar ve oturuma katılım örnekleri hazırdır. Ring Salonu üç kişiliktir;
17.00 oturumuna dört üye kayıtlı olduğu için sonuncusu bekleme listesindedir. Oturumlar ilk veri oluşturulurken bugün,
dün ve yarına göre yerleştirilir. Uygulama günlerce açık kalırsa bu oturumların
tarihleri ilerlemez; yeni gün örneklerini almak için yeniden başlatın.

**Varsayılan Memory modunda yeniden başlatma bütün değişiklikleri sıfırlar.**
Postgres modunda değişiklikler veritabanında kalır. Giriş sistemi ve gerçek
ödeme entegrasyonu yoktur. Public demo yalnızca sentetik Memory verisi kullanır;
bu modda bugünkü örnek oturumların günü her okumada güncellenir.

## Supabase PostgreSQL kurulumu

Verinin kalıcı olması için bu adımlar gereklidir. SQL dosyaları
C# modelleriyle aynı alanları kurar; daha önce var olan bir Supabase şeması varsayılmaz.

| Model | `studio` tablosu ve sütunları |
|---|---|
| Room | `rooms(id, name, capacity)` |
| Trainer | `trainers(id, name, hourly_fee)` |
| LessonType | `lesson_types(id, name)` |
| Session | `sessions(id, session_date, start_time, lesson_type_id, room_id, trainer_id)` |
| Member | `members(id, name, monthly_fee)` |
| Enrollment | `enrollments(member_id, lesson_type_id)` |
| MembershipDue | `membership_dues(member_id, period, amount, is_paid, paid_on)` |
| SessionRegistration | `session_registrations(id, session_id, member_id)` |

DTO'daki `lesson`, `room`, `trainer` ilgili kimliklerden okunur; `currency`
servisin `TRY` değeridir, `isRecorded` dönem kaydının varlığından hesaplanır.
JSON saat metni SQL `time` alanına çevrilir. Üye ve oturum kimliklerini DB üretir.

1. Ayrılmış boş bir Supabase ders projesinde **SQL Editor** açın; yönetici
   (`postgres`) rolüyle şu sırayla çalıştırın: `database/01_schema.sql` →
   `database/02_seed.sql` → `database/03_features.sql`. İlk dosya `studio` şemasını, yedi tabloyu, ilişkileri,
   RLS ve `studio_backend` rolünü oluşturur. İsimler zaten varsa hata verir;
   mevcut şemayı silmeyin. İkinci dosya yalnızca sentetik veri ekler ve tekrar
   çalıştırıldığında mevcut kayıtları ezmez; silinmiş örnek kayıtları geri ekleyebilir.
   Tarihler ilk seed gününe göredir; birkaç gün sonra açarsanız Genel Bakış “Bugün ders yok” gösterir.
   Sunum günü için arayüzden o güne birkaç oturum ekleyin. Üçüncü dosya kapasiteyi, ödeme gününü, sekizinci
   tabloyu (`session_registrations`), saat çakışması kuralını, indeksleri ve silme yetkilerini ekler; bir kez
   çalıştırılır. Daha önce ilk iki dosyayı kurduysanız yalnızca üçüncüyü çalıştırın.
2. `studio_backend` için özel bir yönetici oturumunda güçlü bir parola atayın:
   `ALTER ROLE studio_backend PASSWORD '<yalnızca sizin belirlediğiniz parola>';`.
   Gerçek parolayı proje dosyasına veya paylaşılacak SQL'e kaydetmeyin.
3. Supabase **Connect** panelinden host, port ve database bilgisini alın.
   Direct bağlantıda kullanıcı `studio_backend`; IPv4 gereken ortamda
   **Session pooler** kullanıcı adı `studio_backend.<project-ref>` olur.
   Pooler host ve portunu panelden aynen alın; varsaymayın.
4. Supabase kendi kök sertifikasını kullanır; Windows bunu tanımaz ve `VerifyFull` bağlantıyı
   reddeder. Panelde **Database Settings → SSL Configuration** bölümünden sertifikayı indirin,
   proje dışında bir klasöre koyun ve tam yolunu `Root Certificate` değerine yazın. Doğrulamayı kapatmayın.
   Bağlantıyı yalnızca backend user-secrets'e kaydedin (proje klasöründe):

```sh
dotnet user-secrets set "ConnectionStrings:StudioDatabase" "Host=<host>;Port=<port>;Database=postgres;Username=<backend-kullanici>;Password=<parola>;SSL Mode=VerifyFull;Root Certificate=<sertifikanin-tam-yolu>;Timeout=15;Maximum Pool Size=10"
```

Alternatif backend ortam değişkeninin tam adı **`ConnectionStrings__StudioDatabase`**.
Bağlantı dizesi `appsettings.json` ve uygulama komut satırından okunmaz.
User-secrets yalnızca Development ortamında okunur; ortam değişkeni önceliklidir.

5. API'nin bu veritabanını kullanmasını seçin. Ayar kalıcıdır; terminalde de
   Visual Studio'da da geçerlidir:

```sh
dotnet user-secrets set "Storage:Provider" "Postgres"
dotnet run --launch-profile http
```

Bellek moduna dönmek için: `dotnet user-secrets remove "Storage:Provider"`.

Ayarı yalnızca açık terminal için vermek isterseniz, Windows PowerShell:

```powershell
$env:Storage__Provider = "Postgres"
dotnet run --launch-profile http
```

Mac terminali:

```sh
Storage__Provider=Postgres dotnet run --launch-profile http
```

DB seçilmiş ama bağlantı eksik/bozuk, sunucu ulaşılamaz veya şema eksikse
(`03_features.sql` çalıştırılmadıysa da)
uygulama nedeni yazan bir hatayla durur; sessizce Memory moduna dönmez.
`studio` şemasını Supabase Data API exposed schemas listesine eklemeyin.
Backend rolü tablo sahibi veya RLS bypass rolü değildir; yalnızca repository'nin
gerektirdiği okuma/yazma yetkilerine sahiptir. `anon`, `authenticated` ve
`service_role` için bu şemanın erişimi kaldırılır. React'e DB parolası,
bağlantı dizesi veya `service_role` anahtarı verilmez.

**Kalıcılığı gösterme:** Swagger ile POST `/api/members/createMember`, gövde
`{"name":"Kalici Ornek Uye"}` gönderin. Dönen `id` ile GET `/api/members/getMemberById/{id}`
okuyun. API'yi `Ctrl+C` ile kapatın, aynı Postgres ayarıyla yeniden başlatıp
aynı GET'i çağırın: kayıt durmalıdır. Seed'i yeniden çalıştırmak gerekmez.
Ortam değişkeniyle Memory'ye dönmek için Windows'ta `$env:Storage__Provider="Memory"`, Mac'te
`Storage__Provider=Memory dotnet run --launch-profile http` kullanın.

## Aynı projede Render public sınıf demosu

Repo kökündeki çok aşamalı `Dockerfile`, .NET 10 ile derleyip ASP.NET runtime
imajında root olmayan kullanıcıyla çalıştırır. `PORT` okunur ve
`http://0.0.0.0:<PORT>` dinlenir. Varsayılan container portu `10000`.

Render'da ileride **New → Web Service → Docker** seçildiğinde:

| Ayar | Değer |
|---|---|
| Root Directory / Docker Build Context | `StudioManagement.csproj` bulunan repo kökü (`.`) |
| Dockerfile Path | `./Dockerfile` |
| Docker Command | Boş bırakın; Dockerfile ENTRYPOINT kullanılır |
| Health Check Path | `/api/dashboard/getDashboardSummary` |
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `Storage__Provider` | `Memory` |
| `Demo__Public` | `true` |
| `PORT` | Render'ın verdiği değer; varsayılan `10000` |
| `AllowedHosts` | Dockerfile varsayılanı `*`; istenirse gerçek API hostname'i |
| `Cors__AllowedOrigins__0` | Gerçek React frontend origin'i, ör. `https://panel.example.com` |
| `Cors__AllowedOrigins__1` | Yalnızca gerekiyorsa ikinci frontend origin'i |

Origin'de path veya sonda `/` kullanmayın. İlk CORS girdisini değiştirince
varsayılan localhost girdisi de değiştirilir. CORS erişim yetkilendirmesi değildir.
Sunucu tarafında yalnızca şu iki sentetik okuma işlemi açıktır:

```text
GET /api/dashboard/getDashboardSummary
GET /api/sessions/getTodaySessions
```

Bu yollar için GET’e yönelik CORS preflight OPTIONS desteklenir. Üyeler, aidat, ücret,
diğer listeler, bütün yazma metotları ve Swagger public ortamda **404** döner.
Development dışındaki ortamlar, Render (`RENDER=true`) veya container her zaman
public sınırı uygular; `Demo__Public=false` bu sınırı kaldırmaz. Public + Postgres
seçimi başlangıçta reddedilir; public demo kalıcı/özel veritabanını okuyamaz.
Tam yönetici API'si yerel Development içindir.

Vite projesinde (bu teslim frontend dosyalarını değiştirmez):

```dotenv
VITE_API_URL=https://<servis-adiniz>.onrender.com
```

Vite'ı yeniden başlatın veya canlı frontend'i yeniden derleyin; `VITE_` ayarları
istemciye açıktır, yalnızca API adresini koyun. Yukarıdaki React fetch örneği
bu ayarı kullanır. Dağıtımdan sonra canlı GET doğrulaması:

```sh
curl https://<servis-adiniz>.onrender.com/api/dashboard/getDashboardSummary
curl https://<servis-adiniz>.onrender.com/api/sessions/getTodaySessions
```

İlk yanıt `{"rooms":3,"members":12,"trainers":4}` olmalı; ikinci yanıtta
`id,time,lesson,room,trainer` alanları görülmeli. `/api/members/getMembers` ise 404 dönmeli.
Bu teslim sırasında Render deploy veya canlı Supabase değişikliği yapılmadı.

Yerel container kontrolü (Docker kuruluysa):

```sh
docker build -t studio-management-api .
docker run --rm -p 5052:10000 -e Cors__AllowedOrigins__0=http://localhost:5173 studio-management-api
```

Container adresi `http://localhost:5052/api/dashboard/getDashboardSummary`; burada Swagger
kapalıdır. Yerel Swagger için en baştaki `dotnet run` komutunu kullanın.

## Sık takılınan yerler ve doğrulama

- `dotnet` bulunamıyor: runtime yerine **SDK 10** kurun, terminali yeniden açın.
- 5050 kullanımda: önce açık olan API'yi durdurun; aynı projeyi iki kez başlatmayın.
- Swagger 404: `--launch-profile http` ile Development ortamında çalıştırın.
- React ağ hatası: API'nin açık olduğunu, portu ve CORS origin'ini kontrol edin.
- 400: `title`, `detail` veya `errors` alanını okuyun. Saat `17.00`, tarih
  `yyyy-MM-dd`, dönem `yyyy-MM` olmalıdır. Para JSON sayısıdır: `725.50`;
  negatif değer, eksik alan, iki basamaktan fazla kuruş ve geçersiz seçim reddedilir.
- 503: veritabanına ulaşılamadı. Asıl neden ve SQL hata kodu API'nin çalıştığı terminaldedir.
- URL'deki bulunamayan kayıt 404; yazma gövdesindeki geçersiz seçim 400 döner.
- 409: istek mevcut kayıtlarla çakışıyor (bağlı kayıt, aynı ad, aynı dönem, dolu salon veya eğitmen); nedeni `detail` alanındadır.
- Oturum süresi tutulmaz. 17.00 ve 17.30 dersleri çakışma sayılmaz; yalnızca aynı
  başlangıç saati engellenir. Kapasite oturum kaydını reddetmez; fazla üyeler bekleme listesine girer.

Windows'ta API'yi temiz başlangıç verisiyle çalıştırdıktan sonra ikinci terminalde:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/verify-api.ps1
```

Testi API'yi açtığınız gün, temiz Memory başlangıcında çalıştırın; bitince API'yi yeniden başlatın.
Postgres modunda aynı test kalıcı değişiklik yapar; yalnızca geçici test DB'si kullanın.
Mac'te PowerShell 7 kuruluysa `pwsh -File scripts/verify-api.ps1` kullanılabilir;
API'yi çalıştırmak için PowerShell gerekmez. Ek testler:

```powershell
# Docker ile geçici PostgreSQL 17 oluşturur, test edip kaldırır; Supabase'e bağlanmaz.
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/verify-postgres.ps1
# Public container çalışırken (yukarıdaki localhost CORS ayarıyla):
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/verify-public.ps1 -BaseUrl http://localhost:5052 -Origin http://localhost:5173
```

Test PostgreSQL'i yalnızca `127.0.0.1:55439` üzerinde geçici/parolasız açar;
bu test ayarı canlı kurulum için kullanılmaz. Test API portu `5053`.

**Son sürümün doğrulama durumu (23 Aralık 2026, Windows):** derleme 0 uyarı;
`verify-api.ps1` Memory modunda ve gömülü PostgreSQL'de (PGlite, sürüm 19, tek bağlantı) geçti.
Üç SQL dosyası, saat çakışması indeksleri ve rol yetkileri de orada denendi. Eş zamanlı bağlantılar
bu ortamda denenemez. `verify-postgres.ps1` (Docker, PostgreSQL 17) 20 Aralık'ta geçti; saat çakışması
indeksleri ve rapor sorgusundaki `WHERE` eklendikten sonra yeniden çalıştırılmadı.
`verify-public.ps1` herkese açık demo ayarıyla yerelde geçti. API'nin Docker imajı, macOS, canlı Render ve canlı Supabase bu
sürümde denenmedi.

Kurulum referansları: [Render Web Services](https://render.com/docs/web-services),
[Supabase bağlantıları](https://supabase.com/docs/guides/database/connecting-to-postgres),
[Npgsql veri erişimi](https://www.npgsql.org/doc/basic-usage.html).

Swagger için [.NET 10 desteği bulunan Swashbuckle.AspNetCore](https://www.nuget.org/packages/Swashbuckle.AspNetCore/10.3.1)
kullanılır; paket sürümü ve bağımlılıklar kilitlidir.
