# Benzer (mükerrer) ihbar — frontend'in backend'den beklediği alanlar

Hafta 10 (7-13 Aralık 2026). Frontend tarafı örnek veriyle hazır; aşağıdaki alanlar gelince yalnızca veri katmanı değişir, ekranlar değişmez.

Arayüzde "mükerrer" yerine **"benzer ihbar"** ifadesi kullanılıyor. Kodda/alan adlarında `duplicate` kalabilir.

Alan adları **öneri**dir. Farklı isim/yapı seçersen bu dosyayı güncelle, frontend'i ona uydururuz.

## Backend durumu

| Bölüm | Durum | PR |
|---|---|---|
| 1. `POST` → `duplicateOf` | ✅ Yapıldı. Alan adları aynı; `title` ve `locationText` içeriği farklı (aşağıda). | #54 |
| 2. `mine` → `reportCount`, durum senkronu | ✅ Yapıldı. "Çözüldü" için istisna var (aşağıda). | #55 |
| Görsel benzerlik (bağlama kararına fotoğraf da katılıyor) | ✅ Yapıldı. | #56 |
| 3. Kurum havuzu → `duplicateCount`, `similarReports` | ⏳ Bekliyor. Havuz uç noktası yazılırken eklenecek. | — |
| 4. Bilerek yapılmayanlar | Değişmedi. | — |

#54 → #55 → #56 sırayla birbirinin üstüne açıldı; `main`'e bu sırayla merge edilecek.

**Bağlama kuralı:** Aynı kategori şart. Alt kategori ikisinde de var ve aynıysa 30 m, birinde ya da ikisinde boşsa 15 m içindeki açık (çözülmemiş) ihbara bağlanır. Alt kategoriler farklıysa bağlanmaz. Fotoğraflar çok benziyorsa (≥ 0.90) mesafe 30 m'ye çıkar, hiç benzemiyorsa (< 0.60) bağlanmaz. Mesafe her zaman ana ihbara ölçülür; bağlı ihbara bağlanan olmaz, hep ana ihbara bağlanır.

---

## 1. Mobil: `POST /api/Reports` yanıtı

Mevcut istek aynı kalıyor (multipart). Yanıta tek bir **opsiyonel** alan eklenmesi yeterli:

```json
{
  "id": "yeni-ihbar-id",
  "status": "Pending",
  "duplicateOf": {
    "id": "mevcut-ihbar-id",
    "title": "Yol hasarı · Çukur",
    "locationText": "Yaklaşık 16 m uzakta",
    "reportCount": 3
  }
}
```

| Alan | Tip | Zorunlu | Anlamı |
|---|---|---|---|
| `duplicateOf` | object \| null | hayır | Sistem yeni ihbarı mevcut bir ihbara bağladıysa o ihbar. Yeni bağımsız kayıtsa `null` ya da hiç yok. |
| `duplicateOf.id` | string | evet | Bağlanılan (ana) ihbarın id'si. |
| `duplicateOf.title` | string | hayır | Ana ihbarın kategori adı, varsa alt kategoriyle (`Yol hasarı · Çukur`). |
| `duplicateOf.locationText` | string | hayır | Yeni ihbarın ana ihbara uzaklığı (`Yaklaşık 16 m uzakta`). |
| `duplicateOf.reportCount` | int | hayır | Ana ihbarı bildiren toplam kişi (yeni ihbar dahil). Gelmezse "N kişi daha bildirdi" satırı gösterilmez. |

Mobil davranış: `duplicateOf` varsa "Bu sorun zaten bildirilmiş — ihbarınız mevcut kayda bağlandı, İhbarlarım'dan takip edebilirsiniz" penceresi açılır; yoksa her zamanki "İhbarınız gönderildi".

Notlar:
- Yanıt kodu yine `201` (ihbar her durumda kaydediliyor, sadece bağlanıyor). `400` sadece gerçek doğrulama hatası için kalsın; yoksa kullanıcı aynı ihbarı tekrar gönderir.
- Bağlanan ihbar da vatandaşın kendi ihbarı olarak kaydedilmeli ve `GET /api/Reports/mine` listesinde görünmeli. Ayrıntı 2. bölümde.
- Belirsiz eşik durumunda (emin değilsek) `duplicateOf` gönderme; manuel inceleme hafta 12'nin işi.
- Mobil kod: `mobile/akop_mobile/lib/features/reports/domain/report.dart` → `DuplicateOf.fromJson`. Eksik/yanlış tipli alanlarda hata fırlatmaz.
- **Backend notu (#54):** Ana ihbar başka bir vatandaşa ait olabilir. Onun yazdığı başlık ve adres bu vatandaşa gösterilmesin diye `title` kategori adı, `locationText` uzaklık olarak dönüyor. Alan adları ve tipleri aynı, mobilde değişiklik gerekmiyor.
- Bağlanınca yanıttaki `status` da ana ihbarın durumu olarak döner (2. bölümdeki kural).

## 2. Mobil: `GET /api/Reports/mine` (İhbarlarım)

Vatandaş kendi ihbarını İhbarlarım'dan takip eder. Benzer ihbara bağlanan ihbar bu listede **ayrı bir kart olarak kalmalı** ve her ihbarda tek bir **opsiyonel** alan olmalı:

```json
{
  "id": "r-301",
  "title": "Okul önünde çukur",
  "status": "InProgress",
  "reportCount": 5
}
```

| Alan | Tip | Zorunlu | Anlamı |
|---|---|---|---|
| `reportCount` | int | hayır | Bu sorunu bildiren toplam kişi, kullanıcı dahil. Ana ihbar ve ona bağlı tüm ihbarlarda aynı sayı. `1` ya da hiç yoksa satır gösterilmez. |

Mobil davranış: `reportCount > 1` ise kartta ve ihbar detayında "+(reportCount-1) kişi daha bildirdi" yazar (ör. 5 → "+4 kişi daha bildirdi").

İki durumu da kapsamalı:
- **Kullanıcı sonradan geldi**: kendi ihbarı mevcut kayda bağlandı, sayı o kaydın sayısı.
- **Kullanıcı ilk bildiren**: sonradan başkaları onun ihbarına bağlandı, sayı artar.

Notlar:
- **Durum senkronu:** Bağlı ihbarın `status` alanı ana ihbarla aynı dönmeli. Kurum ana ihbarı "Devam eden" yaptığında bağlı ihbar "Onay bekleyen"de kalırsa vatandaş yanlış bilgi görür. Mobil tarafta ek iş yok.
  - **Backend notu (#55):** Ana ihbar `Resolved` ise bağlı ihbar kendi durumunu gösterir. Kurum ana ihbarı kapattığında, aynı yerde sorunu yeniden bildiren vatandaşın ihbarı kendiliğinden "Çözüldü" görünmesin diye. Çözülmüş ana ihbara yeni ihbar zaten bağlanmıyor.
- **Gizlilik:** Yalnızca sayı döner. Diğer bildirenlerin adı, fotoğrafı ve açıklaması `mine` cevabına girmemeli.
- Mobil kod: `api_report_repository.dart` → `_report`, `report_card.dart` → `ReporterCount`.

## 3. Web (kurum paneli): ihbar havuzu listesi

Kurum havuzu uç noktası henüz yok (`web/akop_admin/src/features/kurum/pool.ts` örnek veri kullanıyor). Havuzdaki her ihbara iki alan eklenmesi bekleniyor:

```json
{
  "id": "r-101",
  "title": "Okul önünde derin çukur",
  "duplicateCount": 2,
  "similarReports": [
    {
      "id": "r-201",
      "title": "Okul girişinde çukur var",
      "status": "Pending",
      "createdAt": "2026-12-03T09:00:00Z",
      "distanceMeters": 8,
      "similarity": 0.93
    }
  ]
}
```

| Alan | Tip | Anlamı |
|---|---|---|
| `duplicateCount` | int | Bu ihbara bağlanmış benzer ihbar sayısı. Listede "+N benzer ihbar" rozeti. `0` ise rozet yok. Ana ihbarda `duplicateCount == reportCount - 1` olmalı (mobildeki `reportCount` kullanıcı dahil toplam). |
| `similarReports` | array | Ayrıntı panelinde "Benzer ihbarlar" listesi. Boşsa panel gizli. |
| `similarReports[].status` | `Pending` \| `InProgress` \| `Resolved` | Mevcut durum enum'u. |
| `similarReports[].createdAt` | ISO 8601 UTC | |
| `similarReports[].distanceMeters` | number | Ana ihbara mesafe (metre). Frontend tam sayıya yuvarlar. |
| `similarReports[].similarity` | number 0-1 | Görsel + konum benzerlik skoru. Frontend "%93 benzer" olarak gösterir. |

`similarReports` listeyi şişirirse yalnızca detay uç noktasında (`GET /api/Reports/{id}`) dönebilir; o zaman haber ver, detayı ayrı istek yaparız.

**Backend notu:** Bu bölüm henüz yapılmadı; kurum havuzu uç noktasıyla birlikte gelecek. #56'dan sonra hesaplanabilen değer **yalnızca fotoğraf benzerliği** (iki ihbarın fotoğrafları arasındaki en yüksek benzerlik); konum ayrı alan olarak `distanceMeters`'ta. Fotoğrafı olmayan ya da eski model dosyasıyla yüklenmiş ihbarlarda `similarity` `null` olabilir; o durumda frontend yüzdeyi göstermesin. Ölçümlerde aynı ağacın farklı fotoğrafları 0.77–0.94 arasında çıktı, yani "%80 benzer" düşük bir değer değil.

## 4. Bilerek yapılmayanlar

- **Birleştir / "Benzer değil" butonları:** PDF'te hafta 12 (React manuel inceleme ekranı). O hafta için `POST /api/Reports/{id}/merge` benzeri bir uç nokta gerekecek.
- **Konum adımında yakındaki açık ihbarlar (mobil harita pinleri):** PostGIS yakınlık sorgusu (`353485a`) repository'de var ama HTTP uç noktası yok. Açılırsa (`GET /api/Reports/nearby?lat=&lng=&radius=&categoryCode=`) mobilde haritada gösterebiliriz.

## 5. Lokal test notu

- Mevcut lokal `akop_report` veritabanında PostGIS eklentisi ve `AddLocationPointToReport` migration'ı yok; `akop-identity-db` container'ı düz `postgres:17` imajı. PostGIS'li sürümü çalıştırmak için `postgis/postgis:17-3.5` gibi bir imaj gerekecek.
- PR'lar merge edildikten sonra ReportService migration'ları uygulanmalı (`AddDuplicateOfToReport`, `AddEmbeddingToReportImage`).
- Görsel benzerlik için model dosyası yeniden üretilmeli: `ai/scripts/export_onnx.py` çalıştırılınca ONNX dosyası fotoğraf vektörünü de döndürür. Eski model dosyasıyla servis çalışır, kategori önerisi devam eder; yalnızca bağlama kararı fotoğrafa bakmadan konuma göre verilir.
