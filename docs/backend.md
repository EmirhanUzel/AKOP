# AKOP Backend: yerel kurulum ve demo

Bu belge backend'i sıfırdan yerelde çalıştırmayı, demo verisini yüklemeyi ve
haftalık demoda gösterilen uçtan uca akışı anlatır.

## 1. Servisler

| Servis | Port | Veritabanı | Görev |
|---|---|---|---|
| IdentityService | 5101 | IdentityDb | Hesaplar, giriş, roller (JWT) |
| InstitutionService | 5102 | InstitutionDb | Kurumlar, birimler, sorumlu kurum eşleşmesi |
| ReportService | 5103 | ReportDb (PostGIS) | İhbarlar, fotoğraflar, öncelik, il/ilçe, kurum havuzu |
| RoutingService | 5104 | RoutingDb | İhbarın kurumlara önerilmesi, üstlenme ve ret |
| WorkOrderService | 5105 | WorkOrderDb (`akop_workorder`) | İş emirleri, durum geçişleri ve işlem geçmişi |

Servisler birbirinin veritabanına erişmez; HTTP ile konuşur.

## 2. Gereksinimler

- .NET SDK 10 ve `dotnet-ef` aracı: `dotnet tool install --global dotnet-ef`
- PostgreSQL 16 veya üstü, **PostGIS eklentisiyle** (ReportService konum sorguları için).
  Docker kullanılıyorsa `postgis/postgis:17-3.5` imajı yeterli.
- Python 3 (yalnızca demo verisi script'i için)

## 3. Veritabanları

Her servis için ayrı bir veritabanı oluşturulur, örneğin:

```sql
CREATE DATABASE akop_identity;
CREATE DATABASE akop_institution;
CREATE DATABASE akop_report;
CREATE DATABASE akop_routing;
```

ReportService'in veritabanında PostGIS açık olmalı (migration da açmaya çalışır,
ama kullanıcının yetkisi yoksa elle açılır):

```sql
\c akop_report
CREATE EXTENSION IF NOT EXISTS postgis;
```

## 4. Gizli ayarlar (user-secrets)

Bağlantı dizeleri ve anahtarlar repoya girmez; her serviste `dotnet user-secrets`
ile girilir. Komutlar ilgili servisin klasöründe çalıştırılır
(ör. `backend/src/ReportService`).

| Anahtar | Identity | Institution | Report | Routing | WorkOrder |
|---|---|---|---|---|---|
| `ConnectionStrings:IdentityDb` | ✓ | | | | |
| `ConnectionStrings:InstitutionDb` | | ✓ | | | |
| `ConnectionStrings:ReportDb` | | | ✓ | | |
| `ConnectionStrings:RoutingDb` | | | | ✓ | |
| `ConnectionStrings:WorkOrderDb` | | | | | ✓ |
| `Jwt:Key`, `Jwt:Issuer`, `Jwt:Audience` | ✓ | ✓ | ✓ | ✓ | ✓ |
| `ServiceAuth:Key` | | ✓ | ✓ | ✓ | ✓ |

- **JWT değerleri beş serviste aynı olmalı.** Token'ı IdentityService üretir,
  diğerleri aynı anahtarla doğrular.
- **`ServiceAuth:Key` dört serviste aynı olmalı.** WorkOrderService bu anahtarla Routing'e (üstlenen birim) ve Report'a (iş bitince çözme) gider. Servisler arası uçlar
  (`/internal/*` ve `responsible`) bu anahtarı `X-Service-Key` başlığında ister.
  Vatandaşın ya da kurumun JWT'si bu uçları açmaz. Anahtar yoksa bu uçlar 503 döner.
  Rastgele bir değer yeterli, ör. `openssl rand -base64 32`.

Örnek:

```bash
cd backend/src/RoutingService
dotnet user-secrets set "ConnectionStrings:RoutingDb" "Host=localhost;Port=5432;Database=akop_routing;Username=...;Password=..."
dotnet user-secrets set "Jwt:Key" "<diğer servislerle aynı>"
dotnet user-secrets set "Jwt:Issuer" "<diğer servislerle aynı>"
dotnet user-secrets set "Jwt:Audience" "<diğer servislerle aynı>"
dotnet user-secrets set "ServiceAuth:Key" "<Institution ve Report ile aynı>"
```

Servis adresleri (`ServiceUrls`) `appsettings.json` içinde, varsayılanı localhost portları.

## 5. Migration'lar

Her servisin klasöründe:

```bash
dotnet ef database update
```

Sıra önemli değil; servisler arası yabancı anahtar yok.

## 6. Yapay zekâ model dosyaları

Kategori önerisi ve benzer ihbar tespitindeki fotoğraf benzerliği için
`ai/models/akop_category.onnx` ve `akop_category.json` gerekir. Dosyalar büyük
olduğu için repoda değil, README'deki Drive klasöründe. İkisi birlikte
`ai/models/` altına kopyalanır.

Model dosyası yoksa ReportService yine çalışır: kategori önerisi verilmez,
benzer ihbar tespiti yalnızca konuma bakar.

## 7. Çalıştırma

Her servis ayrı terminalde, `backend/` klasöründen:

```bash
dotnet run --project src/IdentityService --launch-profile http
dotnet run --project src/InstitutionService --launch-profile http
dotnet run --project src/ReportService --launch-profile http
dotnet run --project src/RoutingService --launch-profile http
```

Testler:

```bash
dotnet test AKOP.slnx
```

## 8. Demo verisi

`backend/scripts/seed_demo.py`, Identity ve Institution çalışırken API üzerinden
şunları oluşturur:

| Kurum | İl / İlçe | Birimler | OrgManager |
|---|---|---|---|
| Çankaya Belediyesi | Ankara / Çankaya | Fen İşleri Müdürlüğü (ROAD_DAMAGE, SIDEWALK), Temizlik İşleri Müdürlüğü (WASTE) | cankaya.yonetici@akop.test |
| Ankara Büyükşehir Belediyesi | Ankara / il geneli | Yol Bakım Dairesi (ROAD_DAMAGE) | buyuksehir.yonetici@akop.test |
| ASKİ | Ankara / il geneli | Şebeke Dairesi (WATER_LEAK) | aski.yonetici@akop.test |

```bash
AKOP_ADMIN_EMAIL=<SystemAdmin e-postası> \
AKOP_ADMIN_PASSWORD=<SystemAdmin parolası> \
AKOP_DEMO_PASSWORD=<yönetici hesaplarının ortak parolası> \
python3 backend/scripts/seed_demo.py
```

- Tekrar çalıştırılabilir; var olan kurum, hesap ve birimi atlar.
- Parolalar ortam değişkeninden okunur, repoya yazılmaz.
- Kurumu güncelleyen bir uç olmadığı için, var olan bir kurumun ilçesi yanlışsa
  script bunu uyarı olarak yazar. Düzeltmek için (pgAdmin'de, InstitutionDb'de):

  ```sql
  UPDATE "Organizations" SET "District" = 'Çankaya' WHERE "Id" = '<uyarıdaki kurum id>';
  ```

- Aynı ildeki başka kurumların da aynı kategoride birimi varsa ihbar onlara da
  önerilir. Demodan önce deneme amaçlı açılmış kurumların birimleri silinmeli.

## 9. Uçtan uca akış

1. Vatandaş mobilden Çankaya'da (ör. Kızılay) "büyük çukur, trafiği engelliyor"
   ihbarı gönderir.
2. ReportService:
   - koordinattan il/ilçeyi bulur (Nominatim): Ankara / Çankaya,
   - benzer açık ihbar varsa ihbarı ona bağlar; yoksa RoutingService'e gönderir.
3. RoutingService, InstitutionService'ten sorumlu kurumları alır ve ihbarı
   her birine önerir: Çankaya Belediyesi / Fen İşleri ve Ankara Büyükşehir / Yol Bakım.
4. Web'de Çankaya hesabıyla havuz (`GET /api/Reports/pool`) ihbarı öncelik sırasıyla
   gösterir; "Üstlen" (`POST /api/Candidates/{id}/accept`) denir.
5. RoutingService diğer adayı kapatır, ReportService'e bildirir; ihbar
   "Devam eden" olur.
6. Mobilde ihbar detayı: "Çankaya Belediyesi üstlendi", durum "Devam eden".

## 10. Uç noktalar (bu haftaya kadar)

### Vatandaş (Citizen)

| Uç | Açıklama |
|---|---|
| `POST /api/Reports` | İhbar oluşturur. Yanıtta `city`, `district`, `routing`, bağlandıysa `duplicateOf` |
| `GET /api/Reports/mine` | Vatandaşın ihbarları; `reportCount` (farklı kişi sayısı) ve `routing` ile. Öncelik vatandaşa dönmez |
| `GET /api/Reports/{id}` | Tek ihbar; `awaitingInfo` ve `infoRequests` (kurumun soruları ve yanıtlar) ile |
| `POST /api/Reports/{id}/info-requests/{requestId}/answer` | Ek bilgi talebini yanıtla (multipart: `Answer`, en fazla 3 `Files`) |

### Birim hesabı (DepartmentManager)

Kurum yöneticisi (OrgManager) kendi kurumunun birimlerine hesap açar. Birim hesabının token'ında
`institutionId` ile birlikte `departmentId` claim'i vardır. Kurum yöneticisi ihbarları birimlere dağıtır;
hiçbir birime yönlendirilemeyen ihbarı da o inceler (karar A, 27 Aralık).

Yetki bölüşümü:
- **Birim hesabı** yalnızca kendi birimine yönlendirilen ihbarları görür (havuz, kuyruk, adaylar) ve onlar üzerinde
  çalışır: üstlenir, reddeder, birleştirir, ayırır, kategori düzeltir, ek bilgi ister, çözer. Başka birimin ihbarı 404.
- **Kurum yöneticisi** ildeki bütün ihbarları görür ve dağıtır: birime aktarır, sahipsiz ihbarı birime atar,
  yeniden yönlendirir. İhbar üzerindeki işlemleri yapamaz (403).

| Uç | Rol | Açıklama |
|---|---|---|
| `POST /api/Users/my-institution/department-managers` | OrgManager | Birim hesabı aç `{ email, password, firstName, lastName, departmentId }`. Birim kuruma ait değilse 400 |
| `GET /api/Users/me` | herkes | Profil; kurum ve birim hesaplarında `institutionId`, `departmentId` ile |
| `GET /api/Users/my-institution/field-staff` | OrgManager, DepartmentManager | Kurumun saha personeli `[{ id, firstName, lastName, email, fullName }]`; iş emrine atanacak kişiler |
| `POST /api/Reports/{id}/assign` | OrgManager | Karar A: ihbarı kurumun bir birimine ata `{ departmentId }`. Kurum aday değilse aday olur; reddedilmiş ya da başka birimdeki aday o birimde yeniden "Değerlendiriliyor" olur. Birim kuruma ait değilse ya da ihbar zaten o birimdeyse 400, başka kurum üstlendiyse 409 |

### İş emirleri (WorkOrderService, 5105)

Durumlar: `Created` → `Assigned` → `InProgress` ⇄ `OnHold` → `Completed`; açık her durumdan `Cancelled`.
Geri adımlar `Assigned → Created` (personel bırakılır) ve `InProgress → Assigned`. `OnHold` ve `Cancelled` için not zorunlu.
Bir ihbarın aynı anda tek açık iş emri olur.

| Uç | Rol | Açıklama |
|---|---|---|
| `GET /api/WorkOrders?status=&reportId=` | üçü | Birim: kendi birimi; saha personeli: kendine atananlar ve ekibine gelip henüz kimseye verilmemiş olanlar (ekip sorumlusu ekibin bütün işlerini görür); kurum yöneticisi: kurumun tamamı |
| `GET /api/WorkOrders/{id}` | üçü | Detay ve işlem geçmişi (`events`), geçilebilecek durumlar (`nextStatuses`), `isOverdue` |
| `POST /api/WorkOrders` | DepartmentManager | Aç `{ reportId, title, description?, dueAt? }`. Yalnızca birimin üstlendiği ihbar için (değilse 409). Açık iş emri varsa 409 |
| `POST /api/WorkOrders/{id}/assign` | DepartmentManager, ekip sorumlusu | `{ teamId?, userId? }`, en az biri. Birim: ekibe, kişiye ya da ekipten kişiye; başka ekibe aktarabilir. Yalnızca `userId` verilirse kişinin ekibi kullanılır. Ekip sorumlusu yalnızca ekibine gelen işi ekibinden birine verir (başka ekip 403, ekip dışı kişi 400). Ekipte olmayan kişi kurumun saha personeli olmalı (400). İlk atamada durum `Assigned` olur. Sahadaki (`InProgress`/`OnHold`) iş kişisiz bırakılamaz (409) |
| `POST /api/WorkOrders/{id}/status` | DepartmentManager, FieldStaff | `{ status, note? }`. Geçersiz geçiş 409. Saha personeli yalnızca `InProgress`, `OnHold`, `Completed`. Ekibe gelmiş kişisiz işi ekipten biri başlatırsa iş onun olur ("üstlendi", müsaitlik ve kapasite kontrol edilir); birim kişisiz işi başlatamaz (409). `Completed` ihbarı (grubuyla) "Çözüldü" yapar; ihbar artık bu birimde değilse 409, ReportService kapalıysa 503 ve iş emri açık kalır |
| `POST /api/WorkOrders/{id}/comments` | DepartmentManager, FieldStaff | Geçmişe not `{ note }` |

Kurum yöneticisi iş emirlerini yalnızca izler. Başka kurumun ya da birimin iş emri 404.

### Saha ekipleri (WorkOrderService, 5105)

| Tablo | Ne tutar |
|---|---|
| `FieldTeams` | Birimin ekibi: ad (birimde tekil), ekip sorumlusu (`LeaderUserId`), aktif/pasif, çalışma saati (`WorkDays` gün bitleri, `WorkStartsAt`–`WorkEndsAt`, Türkiye saati, varsayılan hafta içi 08:00–17:00; bitiş başlangıçtan önceyse gece vardiyası). Ekip silinmez, pasif yapılır |
| `TeamMembers` | Ekipteki saha personeli: kapasite (`MaxOpenWorkOrders`, varsayılan 5, 1–50), elle durum (`Available`/`Unavailable` + not). Bir kişi kurumda tek ekipte |
| `TeamSkills` | Ekibin uzmanlığı: ihbar kategori kodları |
| `StaffLeaves` | Kişinin izinleri `[StartsAt, EndsAt)`; ekip değiştirse de geçerli |

`WorkOrders.AssignedTeamId`: işin verildiği ekip (kişi atanmadan da olabilir). Kurallar `Models/StaffAvailability.cs`'de: kişi ekip pasifse,
elle "müsait değil" yapıldıysa ya da izinliyse iş alamaz; açık iş emri sayısı kapasitesine ulaştıysa da alamaz.

Birim kendi ekiplerini yönetir; kurum yöneticisi kurumun tamamını izler (değişiklik 403). Başka birimin ekibi 404.
Saha personeli yalnızca `GET /api/Teams/me` kullanır. Ekip sorumlusu ayrı bir rol değil: ekipte lider işaretli saha personeli.
Ekip kapasitesi üyelerin kapasitelerinin toplamıdır; ekibin açık işi buna ulaştıysa ekibe yeni iş verilmez.
Mesai dışı ekibe iş yine verilebilir, yalnızca `isWorkingNow: false` görünür.

| Uç | Rol | Açıklama |
|---|---|---|
| `GET /api/Teams?categoryCode=` | OrgManager, DepartmentManager | Ekipler; üyeler `openWorkOrders`, `canTakeWork`, `unavailableReason`, `currentLeave` ile, ekip `workingHours { days[1–7], startsAt, endsAt }`, `isWorkingNow`, `openWorkOrders`, `unassignedWorkOrders`, `capacity`, `availableMembers`, `canTakeWork`, `unavailableReason` ile. `categoryCode` verilirse "kime atayayım" sırası: o işe bakan ekip önce (`matchesCategory`), sonra iş alabilen, sonra müsait üyesi olan, sonra en boş |
| `GET /api/Teams/me` | FieldStaff | Mobil: kendi ekibi, `isLeader`, `leaderName`, uzmanlık, çalışma saati, `me` (kendi doluluğu ve müsaitliği), `myLeaves`, `teamMates` (adlar), `unassignedWorkOrders`. Ekip sorumlusuna `members` (üyelerin doluluğu) da döner. Ekipte değilse 404 |
| `GET /api/Teams/{id}` | ikisi | Tek ekip (aynı biçim) |
| `POST /api/Teams` | DepartmentManager | Ekip aç `{ name, categoryCodes[], workingHours? }`. Günler 1–7, saat `HH:mm`, başlangıç ve bitiş aynı olamaz (400). Uzmanlık birimin kategorilerinden olmalı (değilse 400); birimde aynı ad 409 |
| `PUT /api/Teams/{id}` | DepartmentManager | Tam güncelleme `{ name, isActive, leaderUserId?, categoryCodes[], workingHours? }` (`workingHours` verilmezse değişmez). Lider ekip üyesi olmalı |
| `POST /api/Teams/{id}/members` | DepartmentManager | Üye ekle `{ userId, maxOpenWorkOrders? }` (varsayılan 5, 1–50). Kurumun saha personeli olmalı (400); başka ekipteyse 409 |
| `PUT /api/Teams/{id}/members/{userId}` | DepartmentManager | `{ maxOpenWorkOrders, status: Available|Unavailable, statusNote? }` |
| `DELETE /api/Teams/{id}/members/{userId}` | DepartmentManager | Ekipten çıkar; üzerindeki açık işler ona kalır. Lider idiyse lider boşalır |
| `GET /api/Teams/leaves` | ikisi | Süren ve gelecek izinler |
| `POST /api/Teams/leaves` | DepartmentManager | İzin gir `{ userId, startsAt, endsAt, reason? }`. Kişi birimin ekibinde olmalı (404); en fazla 1 yıl, geçmişte kalmış olamaz, çakışan izin 409 |
| `DELETE /api/Teams/leaves/{id}` | DepartmentManager | İzni sil, 204 |

İş emri atamasında (`POST /api/WorkOrders/{id}/assign`) kapasite ve müsaitlik kontrol edilir: kişi iş alamıyorsa
409 ve neden ("Kapasitesi dolu (5/5 açık iş).", "İzinli (...)", not, "Ekip pasif."); ekibe verilirken ekip pasifse,
üyesi yoksa ya da ekip kapasitesi doluysa da 409. Başka birimin ekibindeki kişi 400.
Ekipte olmayan personele yalnızca izin ve varsayılan kapasite (5) uygulanır. İş emrinde `assignedTeamId` döner.

### Kurum (OrgManager, DepartmentManager, FieldStaff)

| Uç | Rol | Açıklama |
|---|---|---|
| `GET /api/Reports/pool` | hepsi | Kurumun ilindeki ana ihbarlar (birim hesabında yalnızca birime yönlendirilenler), öncelik sırasıyla; `imageUrls`, `awaitingInfo`, `reporterCount` ve bağlı ihbarlar (`similarReports`: id, title, status, createdAt, distanceMeters, similarity) ile. "N kişi bildirdi" farklı vatandaşları sayar |
| `GET /api/Reports/pool/{id}/images/{imageId}` | hepsi | İhbar fotoğrafı (yalnızca kurumun ilindeki ihbarlar) |
| `POST /api/Reports/{id}/info-requests` | DepartmentManager | Vatandaştan ek bilgi iste `{ question }` (10–500 karakter). Açık talep varsa 409 |
| `GET /api/Reports/{id}/info-requests` | hepsi | İhbarın ek bilgi talepleri ve yanıtları |
| `POST /api/Reports/{id}/merge` | DepartmentManager | İhbarı (grubuyla) başka bir ihbarın grubuna bağla `{ targetReportId }` |
| `POST /api/Reports/{id}/unlink` | DepartmentManager | "Benzer değil": bağlı ihbarı gruptan ayır, kendi başına yönlendirilir |
| `GET /api/Reports/review-queue` | hepsi | İnceleme kuyruğu (birim hesabında yalnızca birimin ihbarları): havuzdan bakılması gerekenler, `reasons`, `routing`, `latestInfoRequest`, `possibleDuplicates` ile |
| `POST /api/Reports/{id}/reroute` | OrgManager | Yönlendirilemeyen ihbarı yeniden yönlendir (ret kararları kalır) |
| `POST /api/Reports/{id}/resolve` | DepartmentManager | İhbarı "Çözüldü" yap. Yalnızca üstlenen birim, yalnızca "Devam eden" ana ihbar (değilse 409, başka kurum ya da birim 403). Bağlı ihbarlar da çözülür |
| `POST /api/Reports/{id}/category` | DepartmentManager | Kategori düzelt `{ categoryCode, subcategoryCode? }`; grup birlikte değişir, ihbar yeniden yönlendirilir. Üstlenildiyse 409 |
| `POST /api/Candidates/{id}/department` | OrgManager | İhbarı kurum içinde başka birime aktar `{ departmentId }` (üstlendikten sonra da). Reddedilmiş aday yeniden "Değerlendiriliyor" olur; başka kurum üstlendiyse 409 |
| `GET /api/Candidates/mine` | hepsi | Kuruma önerilen ihbarlar (birim hesabında yalnızca kendi birimi); birim `departmentId` ve `departmentName` ile |
| `POST /api/Candidates/{id}/accept` | DepartmentManager | Üstlen (yalnızca kendi birimindeki aday). Başkası üstlendiyse 409 |
| `POST /api/Candidates/{id}/reject` | DepartmentManager | Reddet. Gerekçe en az 10 karakter |
| `GET /api/Organizations/me/departments` | hepsi | Kurumun birimleri |
| `POST /api/Organizations/me/departments` | OrgManager | Birim ekle `{ name, categoryCodes[] }` |
| `GET /api/MapNotes` | hepsi | Kurumun ortak harita notları `[{ id, latitude, longitude, text, createdByName, createdAt, updatedAt }]`; `createdByName` yazanın e-postası |
| `POST /api/MapNotes` | hepsi | Not ekle `{ latitude, longitude, text }` (metin 1–300 karakter) |
| `PUT /api/MapNotes/{id}` | hepsi | Notu düzenle (aynı gövde). Başka kurumun notu 404 |
| `DELETE /api/MapNotes/{id}` | hepsi | Notu sil, 204. Başka kurumun notu 404 |

### Servisler arası (`X-Service-Key`)

| Uç | Çağıran |
|---|---|
| `GET /api/Organizations/responsible?category=&city=&district=` | RoutingService |
| `POST /internal/routes`, `GET /internal/routes?reportIds=` | ReportService |
| `POST /internal/routes/{reportId}/withdraw` | ReportService (elle birleştirmede) |
| `POST /internal/routes/{reportId}/reroute` | ReportService (kategori düzeltme, gruptan ayırma) |
| `POST /internal/routes/{reportId}/assign` | ReportService (kurum ihbarı birime atadı) |
| `POST /internal/reports/{id}/accepted` | RoutingService |
| `POST /internal/reports/{id}/resolved` | WorkOrderService (iş emri tamamlandı) `{ organizationId, departmentId }`; zaten çözüldüyse değişmez |

### Öncelik

Puan 0–100, okurken hesaplanır (açık kalma süresi zamanla değişir). Kurallar ve
ağırlıklar `ReportService/Priority/PriorityCalculator.cs` başında. Seviyeler:
60+ Acil, 40–59 Yüksek, 20–39 Orta, 20'nin altı Düşük.

## 11. Bilinen kısayollar

- Nominatim ücretsiz servisi saniyede 1 istekle sınırlı; il/ilçe bulunamazsa ihbar
  il/ilçesiz kaydedilir ve yönlendirilemez.
- RoutingService ya da InstitutionService kapalıyken gelen ihbar kendiliğinden yeniden
  yönlendirilmez; `/internal/routes` idempotent olduğu için sonradan çağrılabilir.
- Eski ihbarların il/ilçesi boş; havuzda görünmezler.
- Ek bilgi talebi ve birleştirme kurumun ilindeki her ihbarda yapılabilir; kurumun o ihbarın
  adayı olması şartı yok (havuzla aynı kapsam).
- Ek bilgi talebinde bildirim yok; mobil uygulama ihbar detayını yenileyince görür.
