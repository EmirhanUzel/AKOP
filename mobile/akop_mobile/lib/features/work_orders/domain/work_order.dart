import 'package:latlong2/latlong.dart';

enum WorkOrderStatus {
  created('Oluşturuldu'),
  assigned('Atandı'),
  inProgress('Sahada'),
  onHold('Beklemede'),
  completed('Tamamlandı'),
  cancelled('İptal');

  const WorkOrderStatus(this.label);

  final String label;

  bool get isClosed => this == completed || this == cancelled;

  /// Sunucudaki ad ("InProgress").
  String get apiName => '${name[0].toUpperCase()}${name.substring(1)}';

  static WorkOrderStatus? parse(Object? value) => values.where((s) => s.apiName == value).firstOrNull;
}

/// İşlem geçmişinin bir satırı.
class WorkOrderEvent {
  const WorkOrderEvent({required this.type, required this.createdAt, this.from, this.to, this.note});

  final String type;
  final DateTime createdAt;
  final WorkOrderStatus? from;
  final WorkOrderStatus? to;
  final String? note;

  String get title => switch (type) {
        'Created' => 'İş emri açıldı',
        'Assigned' => 'Personel atandı',
        'Comment' => 'Not eklendi',
        _ => '${from?.label ?? '?'} → ${to?.label ?? '?'}',
      };
}

/// Saha personeline atanan iş emri. [events] yalnızca detayda dolu gelir.
class WorkOrder {
  const WorkOrder({
    required this.id,
    required this.reportId,
    required this.title,
    required this.status,
    required this.createdAt,
    this.description,
    this.dueAt,
    this.isOverdue = false,
    this.nextStatuses = const [],
    this.events = const [],
  });

  final String id;
  final String reportId;
  final String title;
  final WorkOrderStatus status;
  final DateTime createdAt;
  final String? description;
  final DateTime? dueAt;
  final bool isOverdue;

  /// Sunucunun izin verdiği geçişler; kurallar telefonda tekrar yazılmaz.
  final List<WorkOrderStatus> nextStatuses;
  final List<WorkOrderEvent> events;

  /// Saha personeli yalnızca işi ilerletir; atama ve iptal birimin işidir.
  bool canMoveTo(WorkOrderStatus status) =>
      const [WorkOrderStatus.inProgress, WorkOrderStatus.onHold, WorkOrderStatus.completed].contains(status) && nextStatuses.contains(status);

  static WorkOrder fromJson(Map<String, dynamic> j) => WorkOrder(
        id: j['id'] as String,
        reportId: j['reportId'] as String,
        title: j['title'] as String? ?? '',
        status: WorkOrderStatus.parse(j['status']) ?? WorkOrderStatus.assigned,
        createdAt: DateTime.parse(j['createdAt'] as String).toLocal(),
        description: j['description'] as String?,
        dueAt: DateTime.tryParse(j['dueAt'] as String? ?? '')?.toLocal(),
        isOverdue: j['isOverdue'] == true,
        nextStatuses: [for (final s in j['nextStatuses'] as List? ?? const []) ?WorkOrderStatus.parse(s)],
        events: [
          for (final e in (j['events'] as List? ?? const []).whereType<Map<String, dynamic>>())
            WorkOrderEvent(
              type: e['type'] as String? ?? '',
              createdAt: DateTime.parse(e['createdAt'] as String).toLocal(),
              from: WorkOrderStatus.parse(e['fromStatus']),
              to: WorkOrderStatus.parse(e['toStatus']),
              note: e['note'] as String?,
            ),
        ],
      );
}

/// İşin yapılacağı yer: iş emrinin bağlı olduğu ihbardan gelir.
class WorkPlace {
  const WorkPlace({required this.address, required this.location, this.description = '', this.imageUrls = const []});

  final String address;
  final LatLng location;
  final String description;
  final List<String> imageUrls;
}
