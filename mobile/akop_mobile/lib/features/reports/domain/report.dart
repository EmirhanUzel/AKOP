enum ReportStatus {
  pending('Onay bekleyen'),
  inProgress('Devam eden'),
  resolved('Çözülen');

  const ReportStatus(this.label);

  final String label;
}

/// Vatandaşa rozette gösterilen durum: sunucunun üç durumu + ihbarın neyi beklediği ([Report.stage]).
enum ReportStage {
  awaitingInfo('Ek bilgi bekleniyor'),

  /// Uygun kurum bulunamadı ya da kurumların hepsi reddetti; ihbar kurum panelindeki inceleme kuyruğunda.
  manualReview('Manuel incelemede'),
  pending('Onay bekleyen'),
  inProgress('Devam eden'),
  resolved('Çözülen');

  const ReportStage(this.label);

  final String label;
}

/// [values] içinde adı [raw] olan değer (büyük/küçük harf duyarsız); bulunmazsa null.
T? _byName<T extends Enum>(List<T> values, Object? raw) =>
    raw is String ? values.where((v) => v.name.toLowerCase() == raw.toLowerCase()).firstOrNull : null;

enum PriorityLevel {
  critical('Acil'),
  high('Yüksek'),
  medium('Orta'),
  low('Düşük');

  const PriorityLevel(this.label);

  final String label;
}

/// Sunucunun hesapladığı öncelik ve her kuralın gerekçesi ("Trafiği engelliyor").
class ReportPriority {
  const ReportPriority({required this.level, required this.label, this.reasons = const []});

  final PriorityLevel level;
  final String label;
  final List<String> reasons;

  /// Hoşgörülü: alan yoksa ya da seviye tanınmazsa null döner, ekranda öncelik gizlenir.
  static ReportPriority? fromJson(Object? j) {
    if (j is! Map) return null;
    final level = _byName(PriorityLevel.values, j['level']);
    if (level == null) return null;
    final label = j['label'];
    final reasons = j['reasons'];
    return ReportPriority(
      level: level,
      label: label is String && label.isNotEmpty ? label : level.label,
      reasons: reasons is List ? reasons.whereType<String>().toList() : const [],
    );
  }
}

enum RoutingState {
  /// Uygun kurum yok ya da il/ilçe bulunamadı.
  unrouted,

  /// En az bir kurum değerlendiriyor.
  proposed,

  /// Bir kurum üstlendi ([ReportRouting.acceptedBy]).
  accepted,

  /// Tüm adaylar reddetti.
  rejected,
}

/// İhbarın önerildiği kurum ve o kurumun kararı (Proposed / Accepted / Rejected / Closed).
class RoutedOrganization {
  const RoutedOrganization({required this.name, this.departmentName, this.status = ''});

  final String name;
  final String? departmentName;
  final String status;

  bool get isProposed => status.toLowerCase() == 'proposed';
  bool get isRejected => status.toLowerCase() == 'rejected';
}

/// Kurum yönlendirme ve değerlendirme durumu (RoutingService özeti).
class ReportRouting {
  const ReportRouting({required this.state, this.organizations = const [], this.acceptedBy});

  final RoutingState state;
  final List<RoutedOrganization> organizations;

  /// Üstlenen kurumun adı.
  final String? acceptedBy;

  /// Hoşgörülü: alan yoksa ya da durum tanınmazsa null döner, ekranda yönlendirme gizlenir.
  static ReportRouting? fromJson(Object? j) {
    if (j is! Map) return null;
    final state = _byName(RoutingState.values, j['state']);
    if (state == null) return null;
    final orgs = j['organizations'];
    final accepted = j['acceptedBy'];
    return ReportRouting(
      state: state,
      organizations: [
        if (orgs is List)
          for (final o in orgs.whereType<Map>())
            if (o['name'] case final String name when name.isNotEmpty)
              RoutedOrganization(
                name: name,
                departmentName: o['departmentName'] is String ? o['departmentName'] as String : null,
                status: o['status'] is String ? o['status'] as String : '',
              ),
      ],
      acceptedBy: switch (accepted) {
        final String name when name.isNotEmpty => name,
        {'name': final String name} => name,
        _ => null,
      },
    );
  }
}

/// Kurumun vatandaştan istediği ek bilgi ve vatandaşın yanıtı.
class InfoRequest {
  const InfoRequest({
    required this.id,
    required this.question,
    required this.organizationName,
    required this.createdAt,
    this.answer,
    this.answeredAt,
    this.answerImageUrls = const [],
  });

  final String id;
  final String question;
  final String organizationName;
  final DateTime createdAt;
  final String? answer;

  /// Yanıtlanmadıysa null.
  final DateTime? answeredAt;

  /// Yanıtla gönderilen fotoğraflar; [ReportRepository.image] ile indirilir.
  final List<String> answerImageUrls;

  bool get isOpen => answeredAt == null;

  /// Hoşgörülü: kimlik, soru ya da tarih yoksa null döner, talep atlanır.
  static InfoRequest? fromJson(Object? j) {
    if (j is! Map) return null;
    DateTime? date(Object? v) => v is String ? DateTime.tryParse(v)?.toLocal() : null;
    final id = j['id'];
    final question = j['question'];
    final createdAt = date(j['createdAt']);
    if (id is! String || question is! String || createdAt == null) return null;
    final organization = j['organizationName'];
    final images = j['answerImageUrls'];
    return InfoRequest(
      id: id,
      question: question,
      organizationName: organization is String && organization.isNotEmpty ? organization : 'Kurum',
      createdAt: createdAt,
      answer: j['answer'] is String ? j['answer'] as String : null,
      answeredAt: date(j['answeredAt']),
      answerImageUrls: images is List ? images.whereType<String>().toList() : const [],
    );
  }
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
    this.city,
    this.district,
    this.priority,
    this.routing,
    this.duplicateOfReportId,
    this.infoRequests = const [],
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

  /// Sunucunun koordinattan bulduğu il/ilçe; bulunamadıysa null.
  final String? city;
  final String? district;

  /// Gelmezse (eski ihbar ya da backend hazır değil) ekranda gizlenir.
  final ReportPriority? priority;
  final ReportRouting? routing;

  /// Bu ihbar başka bir ihbara bağlandıysa o ana ihbar; süreç ana ihbar üzerinden ilerler.
  final String? duplicateOfReportId;

  /// Kurumların ek bilgi talepleri, eskiden yeniye. Aynı anda en çok biri yanıtsızdır.
  final List<InfoRequest> infoRequests;

  InfoRequest? get openInfoRequest => infoRequests.where((i) => i.isOpen).firstOrNull;

  ReportStage get stage {
    if (status == ReportStatus.resolved) return ReportStage.resolved;
    if (openInfoRequest != null) return ReportStage.awaitingInfo;
    if (status == ReportStatus.inProgress) return ReportStage.inProgress;
    return switch (routing?.state) {
      RoutingState.unrouted || RoutingState.rejected => ReportStage.manualReview,
      _ => ReportStage.pending,
    };
  }
}
