# Enes için: açık PR'lar ve merge sırası (27 Aralık)

Senin `docs/birim-hesabi-api-istegi.md` belgendeki istekler ve bu haftanın iş emri görevi için
açtığım PR'lar aşağıda. Hepsi `main`'den açıldı (yalnızca #86, #85'in üstüne kurulu).

## Karar: A

Hiçbir birime yönlendirilemeyen ihbarı **kurum hesabı** inceler ve uygun birime verir.
Birim hesapları üstlenir, reddeder, çözer; kurum hesabı dağıtır ve izler.

## Merge sırası

| Sıra | PR | Ne yapıyor | Servis |
|---|---|---|---|
| 1 | #77 (senin) | Yönetici görünümü, birim sayfaları, harita araçları; mobil önceliği bırakıyor | web, mobil |
| 2 | #78 | Birimin reddettiği ihbar başka birime verilebilir (belgendeki 2. madde) | Routing |
| 3 | #79 | `POST /api/Reports/{id}/resolve`: ihbarı çözüldü yapma, bağlı ihbarlar da çözülür (3. madde) | Report, Routing |
| 4 | #80 | Havuzda `similarReports` dolu (4. madde) | Report |
| 5 | #81 | "N kişi bildirdi" farklı vatandaşları sayar, vatandaşa öncelik dönmez (6. madde) | Report |
| 6 | #82 | Ortak harita notları `/api/MapNotes` (5. madde) | Institution |
| 7 | #83 | Birim hesabı 1. adım: `DepartmentManager` rolü, `departmentId` claim'i, hesap açma (1. madde) | Identity |
| 8 | #84 | `GET /api/Candidates/mine` yanıtında `departmentId` (1. madde, ek alan) | Routing |
| 9 | #85 | İş emri veri modeli, durum geçişleri, işlem geçmişi (13. hafta görevi) | WorkOrder |
| 10 | #86 | İş emri uçları ve yetkiler (#85'in üstüne kurulu) | WorkOrder |

**Neden bu sıra:** #77 önce, çünkü #81 vatandaşa dönen yanıttan `priority`'yi kaldırıyor; mobil bunu
okumayı #77'de bırakıyor. #86, #85'in commit'ini içeriyor; #85 önce girmeli.

## Çakışmalar

Hepsini bu sırayla yerelde denedim. Üç PR çakışıyor:

| PR | Çakışan dosyalar | Neden |
|---|---|---|
| #81 | `PoolReportDto.cs`, `ReportService.cs`, `docs/backend.md` | #80 ile havuzun aynı satırlarına dokunuyor |
| #84 | `docs/backend.md` | Belge satırları |
| #86 | `docs/backend.md` | Belge satırları |

Bu üçüne gelince haber ver, dalları güncelleyip çakışmayı ben çözerim; sonra merge edersin.
Kodda çakışan tek yer #81, gerisi yalnızca belge.

## Sunucu / yerel kurulumda yapılacaklar

| PR | Ne gerekiyor |
|---|---|
| #82 | InstitutionService: `dotnet ef database update` (yeni `MapNotes` tablosu) |
| #83 | IdentityService: `dotnet ef database update` (`AspNetUsers.DepartmentId`). Servis açılınca `DepartmentManager` rolü kendiliğinden oluşur |
| #85 | Yeni veritabanı `akop_workorder`; WorkOrderService User Secrets'a `ConnectionStrings:WorkOrderDb`, sonra `dotnet ef database update` |
| #86 | WorkOrderService User Secrets'a diğer servislerle aynı `Jwt:Key`, `Jwt:Issuer`, `Jwt:Audience` |

WorkOrderService 5105 portunda çalışır. Web'den çağıracaksan Vite proxy'sine `/workorder` → 5105 eklemen gerekir.

## Frontend için değişenler

- **#79:** Birim sayfasına "Çözüldü" düğmesi eklenebilir: `POST /api/Reports/{id}/resolve`. Yalnızca
  üstlenen kurum, yalnızca `InProgress` ihbar (değilse 409, başka kurum 403).
- **#80:** `similarReports[]` = `{ id, title, status, createdAt, distanceMeters, similarity }`.
  Fotoğraf vektörü yoksa `similarity` `null` olur.
- **#81:** Havuz ve inceleme kuyruğunda yeni `reporterCount` (farklı kişi sayısı). `duplicateCount`
  aynen duruyor. Vatandaşın `reportCount`'u artık farklı kişi sayısı; `priority` vatandaşa dönmüyor.
- **#82:** `mapNotes.ts` için uçlar: `GET/POST /api/MapNotes`, `PUT/DELETE /api/MapNotes/{id}`.
  `createdByName` şimdilik yazanın e-postası (token'da ad yok). Kurumdaki herkes bütün notları
  düzenleyip silebilir. Belgede olmayan `updatedAt` de var.
- **#83:** `GET /api/Users/me` artık `institutionId` ve `departmentId` dönüyor. Birim hesabı açma:
  `POST /api/Users/my-institution/department-managers` `{ email, password, firstName, lastName, departmentId }`
  (OrgManager). Web giriş sayfası şu an yalnızca `OrgManager` kabul ediyor; birim hesabı için
  `DepartmentManager`'ı da kabul etmesi gerekiyor.
- **#84:** Adaylarda `departmentId`; birimi adla değil kimlikle eşleştirebilirsin.
- **#86:** İş emri uçları (`/api/WorkOrders`), ayrıntı `docs/backend.md`'de. Detay yanıtındaki
  `nextStatuses` düğmeleri göstermek için, `isOverdue` gecikme için.

Yerel demo birim hesabı: `fen.cankaya@akop.test` (Çankaya / Fen İşleri). Parolasını ayrıca iletirim.

## Bu PR'lardan sonra kalan

1. **Birim yetkileri (belgendeki 1. madde, 2. adım):** Birim hesabı yalnızca kendi birimini görür ve
   işlem yapar; kurum hesabı üstlenemez/reddedemez/çözemez, yalnızca dağıtır. Karar A için yeni uç:
   kurum, sahipsiz ihbarı bir birime atar (`POST /api/Reports/{id}/assign`).
2. **İş emri entegrasyonu:** İş emri açılırken ihbarı bu birimin üstlendiği doğrulanacak; iş emri
   tamamlanınca ihbar çözülecek; atanan personelin kurumda olduğu doğrulanacak.

İkisi de #79 ve #83'teki koda dokunduğu için bu PR'lar merge edildikten sonra yapılacak.
Birim yetkileri gelene kadar kurumun kısıtlanmadığını unutma: belgende de yazdığın gibi ikisi aynı anda
yayına çıkmalı.
