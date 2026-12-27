import 'package:dio/dio.dart';
import 'package:latlong2/latlong.dart';

import '../../auth/data/auth_repository.dart';
import '../domain/work_order.dart';

/// Sunucu işlemi kabul etmedi (ör. durum bu arada değişti); [message] kullanıcıya gösterilir.
class WorkOrderRejected implements Exception {
  WorkOrderRejected(this.message);

  final String message;
}

abstract interface class WorkOrderRepository {
  /// Giriş yapan saha personeline atanan iş emirleri.
  Future<List<WorkOrder>> mine();

  /// İşlem geçmişiyle birlikte tek iş emri.
  Future<WorkOrder> byId(String id);

  Future<void> changeStatus(String id, WorkOrderStatus status, {String? note});

  Future<void> addNote(String id, String note);

  /// İhbarın adresi, konumu ve fotoğrafları; ihbar kurumun havuzunda değilse null.
  Future<WorkPlace?> place(String reportId);
}

/// WorkOrderService ile konuşur; iş yeri bilgisi ReportService'teki kurum havuzundan gelir.
/// Token ve 401 yenilemesi paylaşılan Dio'daki auth interceptor'ından gelir.
class ApiWorkOrderRepository implements WorkOrderRepository {
  ApiWorkOrderRepository(this._dio, this._baseUrl, this._reportBaseUrl);

  final Dio _dio;
  final String _baseUrl;
  final String _reportBaseUrl;

  String _url(String id) => '$_baseUrl/api/WorkOrders/${Uri.encodeComponent(id)}';

  @override
  Future<List<WorkOrder>> mine() async => _list(await _call(() => _dio.get<dynamic>('$_baseUrl/api/WorkOrders'))).map(WorkOrder.fromJson).toList();

  @override
  Future<WorkOrder> byId(String id) async {
    final data = await _call(() => _dio.get<dynamic>(_url(id)));
    return data is Map<String, dynamic> ? WorkOrder.fromJson(data) : throw NetworkFailure();
  }

  @override
  Future<void> changeStatus(String id, WorkOrderStatus status, {String? note}) =>
      _call(() => _dio.post<dynamic>('${_url(id)}/status', data: {'status': status.apiName, 'note': ?note}));

  @override
  Future<void> addNote(String id, String note) => _call(() => _dio.post<dynamic>('${_url(id)}/comments', data: {'note': note}));

  // shortcut: saha personeline tek ihbar ucu yok, havuzun tamamı çekilir; havuz büyürse GET /pool/{id} istenmeli
  @override
  Future<WorkPlace?> place(String reportId) async {
    final pool = _list(await _call(() => _dio.get<dynamic>('$_reportBaseUrl/api/Reports/pool')));
    final j = pool.where((r) => r['id'] == reportId).firstOrNull;
    if (j == null) return null;
    final area = [j['locationDescription'], j['district'], j['city']].whereType<String>().where((s) => s.isNotEmpty);
    return WorkPlace(
      address: area.join(', '),
      location: LatLng((j['latitude'] as num).toDouble(), (j['longitude'] as num).toDouble()),
      description: j['description'] as String? ?? '',
      imageUrls: [...?(j['imageUrls'] as List?)?.whereType<String>()],
    );
  }

  List<Map<String, dynamic>> _list(dynamic data) => data is List ? data.whereType<Map<String, dynamic>>().toList() : throw NetworkFailure();

  /// 400, 403, 404 ve 409'un nedenini sunucu düz metin yazar.
  Future<dynamic> _call(Future<Response<dynamic>> Function() request) async {
    final Response<dynamic> res;
    try {
      res = await request();
    } on DioException {
      throw NetworkFailure();
    }
    final code = res.statusCode ?? 0;
    if (code >= 200 && code < 300) return res.data;
    if (const [400, 403, 404, 409].contains(code)) {
      final data = res.data;
      throw WorkOrderRejected(data is String && data.trim().isNotEmpty ? data.trim() : 'İşlem yapılamadı. Sayfayı yenileyip tekrar deneyin.');
    }
    throw NetworkFailure();
  }
}
