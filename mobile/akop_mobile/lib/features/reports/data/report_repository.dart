import 'dart:typed_data';

import '../../auth/data/auth_repository.dart';
import '../domain/new_report.dart';
import '../domain/report.dart';
import '../domain/report_category.dart';

/// Sunucu ihbarı reddetti (ör. fotoğraf kuralı); [message] kullanıcıya gösterilir.
class ReportRejected implements Exception {
  ReportRejected(this.message);

  final String message;
}

abstract interface class ReportRepository {
  /// Giriş yapan vatandaşın ihbarları, yeniden eskiye.
  Future<List<Report>> myReports();

  /// Tek ihbarın güncel hâli (öncelik ve kurum yönlendirme durumu dahil).
  Future<Report> byId(String id);

  /// İhbarı fotoğraflarıyla tek istekte oluşturur: ya hep birlikte oluşur ya hiç.
  /// Sunucu aynı sorunun zaten bildirildiğini bulursa yeni ihbar o kayda bağlanır ve o kayıt döner.
  Future<DuplicateOf?> create(NewReport report);

  /// Kurumun ek bilgi talebini yanıtlar: metin zorunlu, [photos] en çok 3 dosya yolu.
  Future<void> answerInfoRequest(String reportId, String requestId, String answer, List<String> photos);

  /// [Report.imageUrls] içindeki bir fotoğrafın baytları.
  Future<Uint8List> image(String path);

  /// Kategoriler ve alt kategorileri.
  Future<List<ReportCategory>> categories();

  /// Fotoğraftan kategori önerisi; [categoryCode] verilirse fotoğrafla uyumu da döner.
  Future<CategorySuggestion> suggestCategory(String photo, {String? categoryCode});
}

/// ReportService API'si hazır olana kadar kullanılan sahte sürüm: tek örnek ihbar döner.
/// Gerçek sürüm aynı arayüzü uygular, ekranlar değişmez.
class FakeReportRepository implements ReportRepository {
  FakeReportRepository({this.reports, this.delay = Duration.zero});

  /// Verilmezse tek örnek ihbar döner.
  final List<Report>? reports;
  final Duration delay;

  /// Her yönlendirme durumu için bir örnek ihbar (ilki listedeki varsayılan örnek); [byId] bunlardan bulur.
  static List<Report> samples() {
    final now = DateTime.now();
    const cankaya = RoutedOrganization(name: 'Çankaya Belediyesi', departmentName: 'Fen İşleri Müdürlüğü', status: 'Proposed');
    return [
      Report(
        id: 'ornek-1',
        title: 'Kaldırımda çukur var',
        status: ReportStatus.inProgress,
        createdAt: now.subtract(const Duration(days: 2)),
        locationText: 'Çankaya, Ankara',
        categoryCode: 'SIDEWALK',
        city: 'Ankara',
        district: 'Çankaya',
        priority: const ReportPriority(level: PriorityLevel.high, label: 'Yüksek', reasons: ['Yaya yolunu engelliyor', 'Büyük hasar']),
        routing: const ReportRouting(
          state: RoutingState.accepted,
          organizations: [RoutedOrganization(name: 'Çankaya Belediyesi', departmentName: 'Fen İşleri Müdürlüğü', status: 'Accepted')],
          acceptedBy: 'Çankaya Belediyesi',
        ),
      ),
      Report(
        id: 'ornek-2',
        title: 'Okul önünde derin çukur',
        status: ReportStatus.pending,
        createdAt: now.subtract(const Duration(hours: 3)),
        locationText: 'Çankaya, Ankara',
        categoryCode: 'ROAD_DAMAGE',
        city: 'Ankara',
        district: 'Çankaya',
        reportCount: 3,
        priority: const ReportPriority(level: PriorityLevel.high, label: 'Yüksek', reasons: ['Trafiği engelliyor', 'Büyük hasar', '3 kişi bildirdi']),
        routing: const ReportRouting(state: RoutingState.proposed, organizations: [
          cankaya,
          RoutedOrganization(name: 'Ankara Büyükşehir Belediyesi', departmentName: 'Yol Bakım Dairesi', status: 'Rejected'),
        ]),
      ),
      Report(
        id: 'ornek-3',
        title: 'Park lambası yanmıyor',
        status: ReportStatus.pending,
        createdAt: now.subtract(const Duration(hours: 5)),
        locationText: '39.91000, 32.85000',
        categoryCode: 'LIGHTING',
        priority: const ReportPriority(level: PriorityLevel.medium, label: 'Orta', reasons: ['Oyun alanını etkiliyor']),
        routing: const ReportRouting(state: RoutingState.unrouted),
      ),
      Report(
        id: 'ornek-4',
        title: 'Konteyner taşmış',
        status: ReportStatus.pending,
        createdAt: now.subtract(const Duration(days: 1)),
        locationText: 'Keçiören, Ankara',
        categoryCode: 'WASTE',
        city: 'Ankara',
        district: 'Keçiören',
        priority: const ReportPriority(level: PriorityLevel.low, label: 'Düşük', reasons: ['Kötü koku var']),
        routing: const ReportRouting(state: RoutingState.rejected, organizations: [
          RoutedOrganization(name: 'Keçiören Belediyesi', departmentName: 'Temizlik İşleri', status: 'Rejected'),
        ]),
      ),
      Report(
        id: 'ornek-5',
        title: 'Boru patlağı',
        status: ReportStatus.resolved,
        createdAt: now.subtract(const Duration(days: 6)),
        locationText: 'Çankaya, Ankara',
        categoryCode: 'WATER_LEAK',
        city: 'Ankara',
        district: 'Çankaya',
        priority: const ReportPriority(level: PriorityLevel.critical, label: 'Acil', reasons: ['Güvenlik riski', 'Su akmaya devam ediyor']),
        routing: const ReportRouting(
          state: RoutingState.accepted,
          organizations: [RoutedOrganization(name: 'ASKİ', departmentName: 'Şebeke', status: 'Accepted')],
          acceptedBy: 'ASKİ',
        ),
      ),
      Report(
        id: 'ornek-6',
        title: 'Okul girişinde çukur',
        status: ReportStatus.pending,
        createdAt: now.subtract(const Duration(hours: 1)),
        locationText: 'Çankaya, Ankara',
        categoryCode: 'ROAD_DAMAGE',
        city: 'Ankara',
        district: 'Çankaya',
        reportCount: 3,
        duplicateOfReportId: 'ornek-2',
        priority: const ReportPriority(level: PriorityLevel.high, label: 'Yüksek', reasons: ['Trafiği engelliyor', 'Büyük hasar', '3 kişi bildirdi']),
        routing: const ReportRouting(state: RoutingState.proposed, organizations: [cankaya]),
      ),
      Report(
        id: 'ornek-7',
        title: 'Rögar kapağı oynuyor',
        status: ReportStatus.pending,
        createdAt: now.subtract(const Duration(days: 1)),
        locationText: 'Çankaya, Ankara',
        categoryCode: 'ROAD_DAMAGE',
        routing: const ReportRouting(state: RoutingState.proposed, organizations: [cankaya]),
        infoRequests: [
          InfoRequest(
            id: 'talep-1',
            question: 'Kapağın yakından bir fotoğrafını ekler misiniz?',
            organizationName: 'Çankaya Belediyesi',
            createdAt: now.subtract(const Duration(hours: 2)),
          ),
        ],
      ),
    ];
  }

  @override
  Future<List<Report>> myReports() async {
    await Future<void>.delayed(delay);
    return reports ?? [samples().first];
  }

  @override
  Future<Report> byId(String id) async {
    // Sıfır gecikmede zamanlayıcı kurulmaz: detay testleri yenilemeyi beklemeden bitebilir
    if (delay > Duration.zero) await Future<void>.delayed(delay);
    return (reports ?? samples()).where((r) => r.id == id).firstOrNull ?? (throw NetworkFailure());
  }

  @override
  Future<DuplicateOf?> create(NewReport report) => Future<DuplicateOf?>.delayed(delay);

  @override
  Future<void> answerInfoRequest(String reportId, String requestId, String answer, List<String> photos) => Future<void>.delayed(delay);

  @override
  Future<Uint8List> image(String path) async => Uint8List(0);

  @override
  Future<List<ReportCategory>> categories() async => const [
        ReportCategory('SIDEWALK', 'Kaldırım'),
        ReportCategory('PARK', 'Park ve yeşil alan', [ReportSubcategory('BENCH', 'Bank veya oturma alanı')]),
        ReportCategory('OTHER', 'Diğer'),
      ];

  /// Öneri servisi kapalıymış gibi davranır; ihbar akışı öneri olmadan sürer.
  @override
  Future<CategorySuggestion> suggestCategory(String photo, {String? categoryCode}) async => throw NetworkFailure();
}
