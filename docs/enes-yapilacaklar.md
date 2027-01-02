# Enes için: yapılacaklar (2 Ocak)

Bu haftaya kadar olan her şey main'de (#88, #89, #90, #91, #92). Açık tek PR #93.

## 1. #93'ü merge et

[#93 Saha personeli için tek ihbar ucu](https://github.com/EmirhanUzel/AKOP/pull/93) main'e dayanıyor, çakışma yok.
Yalnızca backend'e ve `docs/backend.md`'ye dokunuyor.

Kurulumda yeni bir adım yok:
- Migration yok.
- ReportService artık WorkOrderService'e (5105) gidiyor. Adres `appsettings.json`'da hazır.
- WorkOrderService'teki `ServiceAuth:Key` diğer servislerle aynı olmalı. #91'den beri zaten gerekiyordu; tam akışı denediysen sende vardır.

## 2. Mobil: `place()` tek ihbar ucuna geçsin

`lib/features/work_orders/data/work_order_repository.dart` içindeki `place()` şu an bütün havuzu çekip
ihbarı arıyor. Bunun yerine:

```
GET {REPORT_API}/api/Reports/pool/{reportId}
```

- **200:** Havuz kartıyla aynı nesne (`latitude`, `longitude`, `locationDescription`, `district`, `city`,
  `description`, `imageUrls`…), liste değil tek nesne. Bugünkü alan okuma kodu aynen kalabilir.
- **404:** Saha personeline atanmış iş emri yok ya da ihbar yok. Bugünkü `null` dönüşüyle aynı anlam.
- **503:** WorkOrderService kapalı. `NetworkFailure` olarak gösterilebilir.

Saha personeli, iş emri kapandıktan sonra da ihbarı görür. Kapanan görevlerin detayı açılmaya devam eder.

Fotoğraflar değişmedi: `imageUrls` yine `/api/Reports/pool/{id}/images/{imageId}` adresinden gelir.

Kısayol yorumunu (`// shortcut: saha personeline tek ihbar ucu yok…`) kaldırabilirsin.

## 3. Mobil geçince bana haber ver

Saha personeli hâlâ `GET /api/Reports/pool` ile ildeki bütün ihbarları görebiliyor.
Mobil yeni uca geçince bu ucu saha personeline kapatacağım. Önceden kapatırsam bugünkü mobil sürüm bozulur.

## 4. Web'de küçük bir not

`POST /api/WorkOrders/{id}/assign` artık yalnızca `userId` ister. Personelin adı IdentityService'ten alınır.
`name` göndermeye devam edebilirsin, yok sayılır.

## 5. Önümüzdeki haftalar (Ön Proje takvimi)

| Hafta | Kim | İş |
|---|---|---|
| 14 (4–10 Ocak) | Emirhan | Saha ekibi, ekip üyeleri, uzmanlık, müsaitlik ve kapasite backend'i |
| 15 (11–17 Ocak) | Ortak | React iş emri, ekip ve kapasite ekranları + backend entegrasyonu |
| 16 (18–24 Ocak) | Enes | Flutter saha rolü (büyük kısmı #89'da yapıldı; ekip ve müsaitlik eklenecek) |

14. haftanın uçları netleşince, 15. hafta için web'in kullanacağı uçları ayrı bir md'de yazarım.
