# AKOP: hata, tasarım ve test analizi

Tarih: 22.12.2026. İncelenen sürüm: `ad653f6` (main). Bu belge yalnızca rapordur, kod değişikliği içermez.

Varsayılan yük: demo ve küçük bir pilot, aynı anda birkaç kullanıcı.

Etiketler:

- **[canlı]**: Hata, geçici bir veritabanıyla çalışan servislerde üretildi.
- **[kod]**: Hata yalnızca kod okunarak bulundu.
- **[araç]**: Bir tarama aracının çıktısı.

## Özet

| Bölüm | Mevcut testler | Diğer kontroller |
|---|---|---|
| Backend | 152 / 152 geçti | Paket taramasında 2 uyarı (madde 14) |
| Web | 59 / 59 geçti | eslint ve `tsc` temiz, `npm audit --omit=dev` 0 açık |
| Mobil | 110 / 110 geçti | `flutter analyze` temiz |

Mevcut testler aşağıdaki hataları yakalamıyor.

**Karar:** Temel sağlam, ama yayına hazır değil. Önce 1, 2, 3, 7 ve 12 düzeltilmeli. 8, 11, 12, 13 ve 20 küçük işlerdir.

## Mutlaka düzeltilmeli

### 1. Şifre denemesinde sınır yok [canlı]

[AuthService.cs](../backend/src/IdentityService/Services/AuthService.cs#L83)

- **Nedir:** Giriş yalnızca şifrenin doğruluğuna bakıyor.
- **Sorun:** Art arda 40 yanlış denemeden sonra hesap kilitlenmedi.
- **Çözüm:** `CheckPasswordSignInAsync(..., lockoutOnFailure: true)` kullanılmalı.
- **Yapılmazsa:** Zayıf şifreler deneme yanılmayla bulunur.

### 2. Adres servisi hata verirse ihbar kayboluyor [canlı]

[ReportRepository.cs](../backend/src/ReportService/Repositories/ReportRepository.cs#L107)

- **Nedir:** Şehir bilgisi Nominatim'den geliyor. Havuz yalnızca şehri olan ihbarları gösteriyor.
- **Sorun:** Adres servisi 429 dönünce ihbar şehirsiz kaydedildi. Denenen 3 kurumun hiçbirinde görünmedi. Vatandaşa ise "Uygun kurum aranıyor" yazıyor.
- **Çözüm:** Şehri boş ihbarlar için adres arka planda yeniden sorgulanmalı.
- **Yapılmazsa:** Gerçek ihbarlar sessizce kaybolur.

### 3. Üstlenilen ihbar takılı kalabiliyor [canlı]

[CandidateService.cs](../backend/src/RoutingService/Services/CandidateService.cs#L84)

- **Nedir:** Üstlenme, ReportService'e ayrıca bildiriliyor. Kodda bilinen kısayol olarak not edilmiş.
- **Sorun:** ReportService kapalıyken üstlenme 200 döndü. İhbar sonra hep "Onay bekleyen"de kaldı; ikinci deneme 409 verdi.
- **Çözüm:** Aynı kurum tekrar üstlenirse 409 yerine bildirim yeniden gönderilmeli.
- **Yapılmazsa:** Kısa bir kesinti ihbarı kalıcı olarak bozar; düzeltmek için SQL gerekir.

### 4. Üstlenme ve birleştirme çakışıyor [canlı]

[RouteService.cs](../backend/src/RoutingService/Services/RouteService.cs#L92)

- **Nedir:** İki yönetici aynı ihbara aynı anda işlem yapabiliyor.
- **Sorun:** 8 eşzamanlı denemenin 1'inde iki işlem de 200 aldı, ama üstlenme silindi.
- **Çözüm:** `ReportCandidate` için PostgreSQL `xmin` satır sürümü kullanılmalı.
- **Yapılmazsa:** Kurum işi aldığını sanır, sistemde kaydı olmaz.

### 5. "Geri al" birleştirmeyi tam geri almıyor [canlı]

[ReviewPage.tsx](../web/akop_admin/src/features/kurum/ReviewPage.tsx#L64), [ReportReviewService.cs](../backend/src/ReportService/Services/ReportReviewService.cs#L94)

- **Nedir:** Birleştirme bütün grubu taşıyor, geri alma yalnızca ana ihbarı ayırıyor.
- **Sorun:** A'ya bağlı A2, geri almadan sonra B'de kaldı. Ekran yine "geri alındı" dedi.
- **Çözüm:** Eski grup `ReportLinkEvents` kayıtlarından geri kurulmalı.
- **Yapılmazsa:** İhbarlar yanlış soruna bağlı kalır.

### 6. Ek bilgi yanıtı birleştirmeden sonra kayboluyor [canlı]

[InfoRequestService.cs](../backend/src/ReportService/Services/InfoRequestService.cs#L91)

- **Nedir:** Kurum vatandaşa soru sorabiliyor.
- **Sorun:** Sorusu açık bir ihbar birleştirildi, vatandaş sonra yanıtladı (200). Yanıt ana ihbarda ve kuyrukta görünmedi.
- **Çözüm:** Ana ihbarın detayında bağlı ihbarların soruları da gösterilmeli.
- **Yapılmazsa:** Vatandaşın yanıtını kimse okumaz.

### 7. İlgisiz kurum başka kurumun işini elinden alabiliyor [canlı]

[ReportReviewService.cs](../backend/src/ReportService/Services/ReportReviewService.cs#L156)

- **Nedir:** Kategori değişikliğinde yalnızca il kontrol ediliyor.
- **Sorun:** Aday olmayan ASKİ, Çankaya'nın çukur ihbarını su kaçağı yaptı ve Çankaya'nın adaylığı düştü.
- **Çözüm:** Yönlendirilmiş ihbarda yalnızca aday kuruma izin verilmeli.
- **Yapılmazsa:** Yanlış bir tıklama başka kurumun işini siler.

### 8. Alt kategori değişince reddedilen ihbar geri geliyor [canlı]

[ReportReviewService.cs](../backend/src/ReportService/Services/ReportReviewService.cs#L190)

- **Nedir:** Kategori değişince ret kararları sıfırlanıyor.
- **Sorun:** Yalnızca alt kategori değiştiğinde de ret "önerildi"ye döndü.
- **Çözüm:** `reopenRejected: report.CategoryCode != categoryCode`
- **Yapılmazsa:** Kurum reddettiği işi tekrar görür.

### 9. "N kişi bildirdi" kişi değil ihbar sayıyor [canlı]

[ReportRepository.cs](../backend/src/ReportService/Repositories/ReportRepository.cs#L64)

- **Nedir:** Bu sayı öncelik puanını artırıyor.
- **Sorun:** Aynı kişi 5 ihbar gönderdi. Sonuç "5 kişi" oldu, öncelik Düşük'ten Orta'ya çıktı.
- **Çözüm:** Farklı `CitizenId` değerleri sayılmalı.
- **Yapılmazsa:** Tek kişi önceliği şişirebilir.

### 10. Mobil erken vazgeçip çift ihbar oluşturabilir [süre canlı, mobil akış kod]

[auth_controller.dart](../mobile/akop_mobile/lib/features/auth/application/auth_controller.dart#L17)

- **Nedir:** Mobil, yanıtı en çok 10 saniye bekliyor.
- **Sorun:** Sunucunun ilk isteği 18 sn sürdü (belleği dolu bir makinede), sonrakiler 3-4 sn. Süre aşılırsa ihbar kaydolur, ama ekranda "gönderilemedi" yazar.
- **Çözüm:** İhbar gönderiminde süre 60 sn yapılmalı.
- **Yapılmazsa:** Kullanıcı tekrar gönderir ve 9. maddedeki sayı da şişer.

### 11. İhbar taslağı sonraki kullanıcıya kalıyor [kod]

[auth_controller.dart](../mobile/akop_mobile/lib/features/auth/application/auth_controller.dart#L92)

- **Nedir:** Taslak yalnızca başarılı gönderimden sonra siliniyor.
- **Sorun:** Çıkış yapınca silinmiyor. Aynı telefonda giren kişi önceki fotoğraf ve konumu görür.
- **Çözüm:** `signOut` içinde taslak sıfırlanmalı.
- **Yapılmazsa:** Kişisel veri sızar.

### 12. Yerel araç klasörü ignore edilmemiş [araç]

[.gitignore](../.gitignore)

- **Nedir:** `.claude/` klasörü kişiye özel yerel dosyalar tutuyor.
- **Sorun:** Klasör `.gitignore` içinde değil; `git add .` onu ekler.
- **Çözüm:** `.gitignore` dosyasına `.claude/` eklenmeli.
- **Yapılmazsa:** Yerel ve özel dosyalar yanlışlıkla repoya girer.

## Düzeltilmeli

### 13. Kategori önerisi sözü tutulmuyor [canlı]

[detail_step.dart](../mobile/akop_mobile/lib/features/reports/presentation/new_report/detail_step.dart#L170)

- **Nedir:** Ekranda "Boş bırakırsanız sistem sizin için önerir" yazıyor.
- **Sorun:** Sunucu boş kategoriyi doldurmuyor, ihbar yönlendirilmiyor.
- **Çözüm:** Metin "Boş bırakırsanız ihbar elle incelenir" olmalı.
- **Yapılmazsa:** Kullanıcı yanlış bilgilenir.

### 14. Güvenlik açığı bildirilmiş iki paket var [araç]

[IdentityService.csproj](../backend/src/IdentityService/IdentityService.csproj#L12)

- **Nedir:** `dotnet list package --vulnerable` uyarı verdi.
- **Sorun:** `Microsoft.Bcl.Cryptography` 10.0.2 yüksek (4 serviste, dolaylı; GHSA-jhxf-6qff-p2jg), `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 10.0.12 orta seviye (GHSA-47j5-f64q-w7xc).
- **Çözüm:** İkisi de yamalı sürüme yükseltilmeli.
- **Yapılmazsa:** Bilinen açıklarla yayına çıkılır.

### 15. Web oturumu 30 dakikada bitiyor [kod]

[session.ts](../web/akop_admin/src/features/auth/session.ts#L5)

- **Nedir:** Yenileme anahtarı (refresh token) kullanılmıyor; kodda bilinen kısayol.
- **Sorun:** Yönetici iş ortasında atılır. Çıkış yapmak da anahtarı sunucuda iptal etmez.
- **Çözüm:** 401 gelince oturum yenilenmeli, çıkışta anahtar iptal edilmeli.
- **Yapılmazsa:** Yarım kalan formlar kaybolur.

### 16. Giriş sisteminin testi yok, CI yok [kod]

`backend/src/IdentityService`

- **Nedir:** Institution, Report ve Routing servislerinde test var, IdentityService'te yok.
- **Sorun:** Rol veya token hatasını hiçbir test yakalamaz. Repoda testleri PR'da çalıştıran bir workflow da yok.
- **Çözüm:** Giriş, token yenileme ve rol için birkaç test, bir de GitHub Actions dosyası eklenmeli.
- **Yapılmazsa:** Güvenlik hatası fark edilmeden main'e girer.

### 17. Havuz ve inceleme kuyruğu veriyle yavaşlar [kod]

[ReportService.cs:498](../backend/src/ReportService/Services/ReportService.cs#L498), [ReportService.cs:547](../backend/src/ReportService/Services/ReportService.cs#L547)

- **Nedir:** İki liste de önce bütün illerin ihbarlarını belleğe alıyor.
- **Sorun:** Kuyruk ayrıca bekleyen her ihbar için bir sorgu atıyor. Sayfalama yok.
- **Çözüm:** İl filtresi SQL'e taşınmalı, embedding yüklenmemeli.
- **Yapılmazsa:** Veri büyüdükçe ekranlar ağırlaşır.

### 18. Havuz ekranı kullanışsız [canlı, sıralama kod]

[ReportDetail.tsx](../web/akop_admin/src/features/kurum/ReportDetail.tsx#L44), [PoolPage.tsx](../web/akop_admin/src/features/kurum/PoolPage.tsx#L28), [pool.ts](../web/akop_admin/src/features/kurum/pool.ts#L104)

- **Nedir:** Detay, listenin en altında açılıyor.
- **Sorun:** 20 ihbarda sayfa her tıklamada en alta kayıyor, klavye odağı listede kalıyor. Görülen "yeni ihbar" bilgisi sekme değişince unutuluyor (sayı 10'dan 11'e döndü). Eşit puanda sunucu eski ihbarı, web yeniyi öne alıyor.
- **Çözüm:** Detay listenin yanında açılmalı, odak oraya taşınmalı. Sıralama sunucuya bırakılmalı, `seen` bilgisi üst bileşende tutulmalı.
- **Yapılmazsa:** En çok kullanılan ekran yorucu kalır, eski ihbarlar altta bekler.

### 19. Kayıt formları kuralları eksik söylüyor [canlı]

[ManagerForm.tsx](../web/akop_admin/src/features/organizations/ManagerForm.tsx#L87), [RegisterDto.cs](../backend/src/IdentityService/DTOs/RegisterDto.cs#L9)

- **Nedir:** Yönetici ekleme formu şifre kurallarını listeliyor.
- **Sorun:** Rakam şartı yazmıyor, `Abcdef!` reddediliyor. 256 karakterden uzun e-posta da 500 hatası veriyor.
- **Çözüm:** İpucuna "rakam", e-postaya `[MaxLength(256)]` eklenmeli.
- **Yapılmazsa:** Kullanıcı neden reddedildiğini anlamaz.

## Olsa iyi olur

### 20. Küçük erişilebilirlik hataları [canlı]

[index.html](../web/akop_admin/index.html#L2)

- **Nedir:** Türkçe sayfa `lang="en"` olarak işaretli.
- **Sorun:** Ekran okuyucu metni İngilizce okuyabilir. "Düşük" etiketinin kontrastı 4,34; sınır 4,5.
- **Çözüm:** `lang="tr"` yapılmalı, etiket yazısı biraz koyulaştırılmalı.
- **Yapılmazsa:** Görme engelli kullanıcılar zorlanır.

## Diğer küçük konular

- Kurum ve birim düzenlenemiyor; ilde yazım hatası olursa kuruma ihbar gitmez.
- Mobilde Mesajlar ve Görevler ekranları boş.
- Mobilde konum bulununca, elle seçilen nokta ezilebiliyor.
- Android release sürümü debug anahtarıyla imzalı.
- İlk SystemAdmin hesabının nasıl açılacağı `backend.md` içinde yok.
- `PlaceName.cs` iki serviste kopya.

## İyi olanlar

- Web tasarımı tutarlı.
- 375 px genişlikte havuz ekranında yatay taşma yok.
- Gezilen web ekranlarında konsol hatası çıkmadı.

## Kontrol edilmeyenler

- Mobil uygulama emülatörde açılmadı; mobil bulgular kod ve testlerden.
- Gerçek Nominatim kullanılmadı; canlı testlerde yerel bir taklit servis vardı.
- `ai/` betikleri, migration'lar ve iOS projesi incelenmedi.
