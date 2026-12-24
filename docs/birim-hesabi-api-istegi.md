# Birim hesabı, harita notu ve bağlı ihbarlar: backend istekleri

Bu belge, panelde yapılan "yönetici görünümü" değişikliğinin backend'de kalan kısmını anlatır. Frontend tarafı hazırdır ve bugünkü uçlarla çalışır. Aşağıdakiler yapılana kadar eksik kalan davranış her maddede yazılıdır.

Yol ve alan adları öneridir. Değişirse frontend'e haber verilmesi yeterlidir.

## Emirhan'ın vereceği karar

**Hiçbir birime yönlendirilemeyen ihbarı kim inceleyecek?**

Bugün bu ihbarlar her birimin İnceleme sayfasında görünüyor. Aynı ihbara birden fazla birim bakabilir ya da herkes başkasını bekleyebilir.

| Seçenek | Sonucu |
|---|---|
| A. Kurum hesabı | Tek sorumlu olur, kurum ihbarı uygun birime verir. Kurumun aday olmadığı ihbarı birime atayabilmesi için yeni uç gerekir. Frontend İnceleme'yi kurum görünümüne de ekler. |
| B. Bütün birimler | Bugünkü davranış, frontend değişmez. Sahipsiz kalma riski sürer. |
| C. Seçilen tek birim | Kurum bir "karşılama birimi" belirler. Birim kaydına yeni alan gerekir. |

Karar: _Emirhan yazacak_

## Öncelik sırası

| Sıra | İstek | Servis | Olmazsa ne eksik kalır |
|---|---|---|---|
| 1 | Birim hesabı ve yetkisi | Identity, Routing, Report | Kurum hesabı birim sayfasına geçip Üstlen/Reddet yapabilir |
| 2 | Birimin reddi kuruma dönsün | Routing | Bir birim reddedince ihbar bütün kurumdan düşer, başka birime yönlendirilemez |
| 3 | İhbarı çözüldü yapma | Report | "Çözülen" sayısı hep 0 kalır |
| 4 | Bağlı ihbarların listesi | Report | Yalnızca sayısı görünür |
| 5 | Ortak harita notu | Institution ya da Report | Not yalnızca yazıldığı tarayıcıda durur |
| 6 | Kişi sayısı ve vatandaşa dönen öncelik | Report | Tek kişi önceliği yükseltebilir |

## 1. Birim hesabı ve yetkisi

**Bugün:** `AppUser` yalnızca `InstitutionId` taşır. Kurum tarafında `OrgManager` ve `FieldStaff` rolleri vardır, ikisi de birime bağlı değildir. Üstlen, reddet ve birim değiştirme uçlarının hepsi `OrganizationManagerOnly` ister.

**İstenen:**

- Yeni rol: `DepartmentManager`.
- `AppUser.DepartmentId` (`Guid?`) ve token'da `departmentId` claim'i.
- `POST /api/Users/my-institution/field-staff` benzeri bir uçla `OrgManager`'ın kendi kurumunun birimine hesap açabilmesi. Birimin o kuruma ait olduğu sunucuda doğrulanmalı.

| İşlem | OrgManager | DepartmentManager |
|---|---|---|
| Havuzu ve adayları görme | Kurumun tamamı | Yalnızca kendi birimi |
| Birime yönlendirme (`Candidates/{id}/department`) | Evet | Hayır |
| Üstlen / Reddet | Hayır | Kendi birimindeki ihbar |
| Kategori değiştirme, ek bilgi isteme | Hayır | Kendi birimindeki ihbar |
| Birleştirme, ayırma, yeniden yönlendirme | Hayır | Kendi birimindeki ihbar |

Birim süzgeci istemciden gelen parametreyle değil, token'daki `departmentId` ile yapılmalı.

Kurumun kısıtlanması birim hesaplarıyla aynı anda yayına alınmalı. Önce kısıtlanırsa ihbarları üstlenecek kimse kalmaz.

Hiçbir birime yönlendirilemeyen ihbarın yetkisi aşağıdaki karara bağlıdır.

**Aday yanıtına ek alan:** `GET /api/Candidates/mine` yalnızca `departmentName` dönüyor. `departmentId` de dönerse frontend birimi adla değil kimlikle eşleştirir. Bugün birimin adı değişirse eski ihbarlar tabloda eski adla ayrı satırda görünür.

**Backend hazır olunca frontend:** `KurumPage.tsx` birimi adresteki `?birim=` yerine girişten alacak. Ekranlar hazır.

## 2. Birimin reddi kuruma dönsün

**Bugün:** `Reject` adayı `Rejected` yapar. `ChangeDepartmentAsync` yalnızca `Proposed` ve `Accepted` adayı kabul ettiği için kurum bu ihbarı başka birime yönlendiremez.

**İstenen:** Birimin reddi "bu birimin işi değil" sayılsın, gerekçesiyle kuruma dönsün ve kurum başka birime yönlendirebilsin. En küçük çözüm, `ChangeDepartmentAsync`'in `Rejected` adayı da kabul edip `Proposed`'a çevirmesidir. Ret kaydı `RoutingDecision` içinde kalmalı. İhbarı bu arada başka kurum üstlendiyse 409 dönmeli.

## 3. İhbarı çözüldü yapma

**Bugün:** `ReportStatus.Resolved` tanımlı ve okunuyor, ama ihbarı bu duruma geçiren bir uç yok.

**İstenen:** `POST /api/Reports/{id}/resolve`

- Yalnızca ihbarı üstlenen birim çağırabilir.
- Yalnızca `InProgress` ihbar çözülebilir, değilse 409.
- Bağlı ihbarlar durumu zaten ana ihbardan aldığı için onlara ayrıca yazmak gerekmez.

Hazır olunca frontend birim sayfasına "Çözüldü" düğmesini ekleyecek.

## 4. Bağlı ihbarların listesi

**Bugün:** Birleştirilen ihbar silinmiyor, `DuplicateOfReportId` ile ana ihbara bağlanıyor. Havuz yalnızca ana ihbarları ve `duplicateCount` değerini dönüyor. `similarReports` her zaman boş.

**İstenen:** `PoolReportDto.SimilarReports` bağlı ihbarlarla dolsun. Frontend bu biçimi bekliyor ve listeyi hemen gösterir:

```json
{
  "id": "guid",
  "title": "Okul girişinde çukur var",
  "status": "Pending",
  "createdAt": "2026-12-20T10:00:00Z",
  "distanceMeters": 8,
  "similarity": 0.93
}
```

`similarity` 0 ile 1 arasındadır. Vatandaş kimliği dönmemeli.

Ana ihbar ile bağlı ihbarlar kalıcı olarak silinmemeli. Bağlama ve ayırma geçmişi `ReportLinkEvent` ile tutuluyor, bu korunmalı.

## 5. Ortak harita notu

**Bugün:** Notlar tarayıcının `localStorage` alanında duruyor. Aynı kurumdan başkası ya da başka bilgisayar göremez.

**İstenen:**

| Uç | Gövde / yanıt |
|---|---|
| `GET /api/MapNotes` | `[{ id, latitude, longitude, text, createdByName, createdAt }]` |
| `POST /api/MapNotes` | `{ latitude, longitude, text }` |
| `PUT /api/MapNotes/{id}` | `{ latitude, longitude, text }` |
| `DELETE /api/MapNotes/{id}` | 204 |

- Kurum token'daki `institutionId` ile belirlenir, başka kurumun notu 404 döner.
- `text` boş olamaz, en çok 300 karakter.

Hazır olunca yalnızca `mapNotes.ts` değişecek.

## 6. Kişi sayısı ve vatandaşa dönen öncelik

- **Kişi sayısı:** Çok kişinin bildirdiği ihbarın önceliği zaten artıyor (kişi başına 5, en çok 20 puan). Ancak `CountLinkedAsync` kişi değil ihbar sayıyor, yani aynı kişinin 5 ihbarı "5 kişi" oluyor. Farklı `CitizenId` değerleri sayılmalı. Ayrıntı: [analiz-raporu.md](analiz-raporu.md), madde 9.
- **Vatandaşa dönen öncelik:** Mobil uygulama önceliği artık göstermiyor. `ReportResponseDto.Priority` yanıtta hâlâ dönüyor, kaldırılabilir. Mobil bu alanı okumadığı için kaldırmak uygulamayı bozmaz. Eski mobil sürümde ise süreç çizelgesindeki "Önceliklendirildi" adımı sürüyor görünür.
