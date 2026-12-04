enum ReportStatus {
  pending('Onay bekleyen'),
  inProgress('Devam eden'),
  resolved('Çözülen');

  const ReportStatus(this.label);

  final String label;
}

/// Yeni ihbarın bağlandığı mevcut ihbar (mükerrer tespiti).
// shortcut: alan adları tahmin; ReportService'in mükerrer yanıtı netleşince yalnızca fromJson değişir.
class DuplicateOf {
  const DuplicateOf({required this.id, this.title = '', this.locationText = '', this.reportCount});

  // İhbar sunucuda zaten kaydedildi: eksik/hatalı alan gönderimi hataya çevirmemeli, yoksa kullanıcı tekrar gönderir.
  factory DuplicateOf.fromJson(Map<String, dynamic> j) => DuplicateOf(
        id: '${j['id']}',
        title: j['title'] is String ? j['title'] as String : '',
        locationText: j['locationText'] is String ? j['locationText'] as String : '',
        reportCount: j['reportCount'] is num ? (j['reportCount'] as num).toInt() : null,
      );

  final String id;
  final String title;
  final String locationText;

  /// Bu ihbarı bildiren kişi sayısı (yeni ihbar dahil); gelmezse gösterilmez.
  final int? reportCount;
}

/// Vatandaşın oluşturduğu bir ihbar (liste ve kart için).
class Report {
  const Report({
    required this.id,
    required this.title,
    required this.status,
    required this.createdAt,
    required this.locationText,
    this.categoryCode,
    this.subcategoryCode,
    this.description = '',
    this.imageUrls = const [],
    this.answers = const {},
    this.reportCount = 1,
  });

  final String id;
  final String title;
  final ReportStatus status;
  final DateTime createdAt;
  final String locationText;
  final String? categoryCode;
  final String? subcategoryCode;
  final String description;

  /// Sunucudaki göreli fotoğraf adresleri; [ReportRepository.image] ile indirilir.
  final List<String> imageUrls;

  /// Dinamik form cevapları: soru kodu → seçenek kodu.
  final Map<String, String> answers;

  /// Bu sorunu bildiren toplam kişi (kullanıcı dahil); benzer ihbarlar tek kayıtta toplanır.
  final int reportCount;
}
