import 'dart:convert';

import 'package:akop_mobile/features/auth/data/auth_repository.dart';
import 'package:akop_mobile/features/reports/data/api_report_repository.dart';
import 'package:akop_mobile/features/reports/data/report_repository.dart';
import 'package:akop_mobile/features/reports/domain/new_report.dart';
import 'package:akop_mobile/features/reports/domain/report.dart';
import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';

/// İstek URL'lerine göre hazır yanıt döner; hiçbir ağ kullanmaz.
class _FakeAdapter implements HttpClientAdapter {
  _FakeAdapter(this.routes);

  final Map<String, (int, Object?)> routes;
  final calls = <RequestOptions>[];

  @override
  Future<ResponseBody> fetch(RequestOptions options, Stream<List<int>>? body, Future<void>? cancel) async {
    calls.add(options);
    await body?.drain<void>(); // multipart dosyası okunup kapanır (Windows silme kilidi)
    final r = routes['${options.method} ${options.uri}'];
    if (r == null) throw DioException.connectionError(requestOptions: options, reason: 'kapalı');
    return ResponseBody.fromString(jsonEncode(r.$2), r.$1, headers: {
      Headers.contentTypeHeader: ['application/json'],
    });
  }

  @override
  void close({bool force = false}) {}
}

(ApiReportRepository, _FakeAdapter) _repo(Map<String, (int, Object?)> routes) {
  final adapter = _FakeAdapter(routes);
  final dio = Dio(BaseOptions(baseUrl: 'http://identity', validateStatus: (s) => s != null && s < 500))..httpClientAdapter = adapter;
  // Telefon eklentisi (JPEG çevirme) testte yok; sahte fotoğraf parçası kullanılır
  Future<MultipartFile> fakePhoto(String _) async => MultipartFile.fromBytes([1, 2, 3], filename: 'photo.jpg');
  return (ApiReportRepository(dio, 'http://report', encode: fakePhoto), adapter);
}

const _created = (201, {'id': 'r1', 'status': 'Pending'});

const _categories = {
  'GET http://report/api/Reports/categories': (200, [
    {'code': 'SIDEWALK', 'name': 'Kaldırım', 'subcategories': [{'code': 'CURB_DAMAGE', 'name': 'Bordür hasarı'}]},
    {'code': 'OTHER', 'name': 'Diğer', 'subcategories': []},
  ]),
};

const _suggestUrl = 'POST http://report/api/Reports/category-suggestions';

void main() {
  test('liste: alanları eşler, yeniden eskiye sıralar', () async {
    final (repo, _) = _repo({
      'GET http://report/api/Reports/mine': (200, [
        {'id': 'a', 'title': null, 'description': 'Çukur', 'categoryCode': 'SIDEWALK', 'latitude': 39.9, 'longitude': 32.8, 'locationDescription': null, 'status': 'Pending', 'createdAt': '2026-11-01T10:00:00Z'},
        {'id': 'b', 'title': 'Lamba yanmıyor', 'description': 'x', 'categoryCode': null, 'latitude': 39.9, 'longitude': 32.8, 'locationDescription': 'Okul önü', 'status': 'InProgress', 'createdAt': '2026-11-05T10:00:00Z'},
      ]),
      ..._categories,
    });
    final list = await repo.myReports();
    expect(list.map((r) => r.id), ['b', 'a']);
    expect(list[0].title, 'Lamba yanmıyor');
    expect(list[0].status, ReportStatus.inProgress);
    expect(list[0].locationText, 'Okul önü');
    expect(list[1].title, 'Kaldırım'); // başlık yoksa kategori adı
    expect(list[1].locationText, '39.90000, 32.80000');
  });

  test('detay: GET /api/Reports/{id} öncelik, yönlendirme ve il/ilçeyi alır', () async {
    final (repo, _) = _repo({
      'GET http://report/api/Reports/a': (200, {
        'id': 'a', 'title': 'Çukur', 'description': '', 'latitude': 39.9, 'longitude': 32.8, 'locationDescription': null,
        'status': 'InProgress', 'createdAt': '2026-12-10T10:00:00Z', 'city': 'Ankara', 'district': 'Çankaya',
        'priority': {'score': 45, 'level': 'High', 'label': 'Yüksek', 'reasons': ['Trafiği engelliyor']},
        'routing': {
          'state': 'Accepted',
          'organizations': [{'name': 'Çankaya Belediyesi', 'departmentName': 'Fen İşleri Müdürlüğü', 'status': 'Accepted'}],
          'acceptedBy': 'Çankaya Belediyesi',
        },
      }),
      ..._categories,
    });
    final r = await repo.byId('a');
    expect(r.locationText, 'Çankaya, Ankara'); // adres tarifi yok: koordinat yerine ilçe, il
    expect(r.priority?.level, PriorityLevel.high);
    expect(r.priority?.reasons, ['Trafiği engelliyor']);
    expect(r.routing?.state, RoutingState.accepted);
    expect(r.routing?.acceptedBy, 'Çankaya Belediyesi');
    expect(r.routing?.organizations.single.departmentName, 'Fen İşleri Müdürlüğü');
  });

  test('detay: sunucu hatasında NetworkFailure', () async {
    final (repo, _) = _repo({'GET http://report/api/Reports/a': (404, null)});
    expect(repo.byId('a'), throwsA(isA<NetworkFailure>()));
  });

  test('liste: açıklama ve fotoğraf adreslerini alır', () async {
    final (repo, _) = _repo({
      'GET http://report/api/Reports/mine': (200, [
        {'id': 'a', 'title': 'T', 'description': 'Çukur var', 'categoryCode': null, 'latitude': 39.9, 'longitude': 32.8, 'locationDescription': null, 'status': 'Pending', 'createdAt': '2026-11-01T10:00:00Z', 'imageUrls': ['/api/Reports/a/images/1', '/api/Reports/a/images/2']},
        {'id': 'b', 'title': 'T', 'description': 'x', 'categoryCode': null, 'latitude': 39.9, 'longitude': 32.8, 'locationDescription': null, 'status': 'Pending', 'createdAt': '2026-11-02T10:00:00Z'},
      ]),
    });
    final list = await repo.myReports();
    expect(list.last.description, 'Çukur var');
    expect(list.last.imageUrls, ['/api/Reports/a/images/1', '/api/Reports/a/images/2']);
    expect(list.first.imageUrls, isEmpty); // imageUrls gelmezse boş liste
  });

  test('liste: reportCount gelirse alınır, gelmezse 1', () async {
    final (repo, _) = _repo({
      'GET http://report/api/Reports/mine': (200, [
        {'id': 'a', 'title': 'T', 'description': 'x', 'latitude': 39.9, 'longitude': 32.8, 'status': 'Pending', 'createdAt': '2026-11-01T10:00:00Z', 'reportCount': 5},
        {'id': 'b', 'title': 'T', 'description': 'x', 'latitude': 39.9, 'longitude': 32.8, 'status': 'Pending', 'createdAt': '2026-11-02T10:00:00Z'},
      ]),
    });
    final list = await repo.myReports();
    expect(list.last.reportCount, 5);
    expect(list.first.reportCount, 1);
  });

  test('fotoğraf: göreli adresi ReportService adresiyle birleştirip bayt olarak ister', () async {
    final (repo, adapter) = _repo({'GET http://report/api/Reports/a/images/1': (200, 'resim')});
    final bytes = await repo.image('/api/Reports/a/images/1');
    expect(bytes, isNotEmpty);
    expect(adapter.calls.single.responseType, ResponseType.bytes);
  });

  test('ek bilgi: talepler eşlenir; yanıt Answer ve Files alanlarıyla gider', () async {
    const answerUrl = 'POST http://report/api/Reports/a/info-requests/i1/answer';
    final (repo, adapter) = _repo({
      'GET http://report/api/Reports/mine': (200, [
        {
          'id': 'a', 'title': 'T', 'description': 'x', 'latitude': 39.9, 'longitude': 32.8, 'status': 'Pending', 'createdAt': '2026-12-18T10:00:00Z',
          'awaitingInfo': true,
          'infoRequests': [{'id': 'i1', 'question': 'Derinliği?', 'organizationName': 'ASKİ', 'createdAt': '2026-12-18T11:00:00Z', 'status': 'Open', 'answer': null, 'answeredAt': null, 'answerImageUrls': []}],
        },
      ]),
      answerUrl: (200, {'id': 'i1'}),
    });
    final report = (await repo.myReports()).single;
    expect(report.openInfoRequest?.question, 'Derinliği?');
    expect(report.stage, ReportStage.awaitingInfo);

    await repo.answerInfoRequest('a', 'i1', '20 cm', ['foto']);
    final form = adapter.calls.last.data as FormData;
    expect(Map.fromEntries(form.fields), {'Answer': '20 cm'});
    expect(form.files.map((f) => f.key), ['Files']);
    expect(adapter.calls.last.receiveTimeout, const Duration(seconds: 60));

    final (late, _) = _repo({answerUrl: (409, 'Bu talep zaten yanıtlandı.')});
    await expectLater(
      late.answerInfoRequest('a', 'i1', '20 cm', const []),
      throwsA(isA<ReportRejected>().having((e) => e.message, 'message', 'Bu talep zaten yanıtlandı.')),
    );
  });

  test('liste: sunucu hatası NetworkFailure olur', () async {
    final (repo, _) = _repo({'GET http://report/api/Reports/mine': (401, null)});
    expect(repo.myReports(), throwsA(isA<NetworkFailure>()));
  });

  test('oluşturma: tek multipart istek, alanlar ve fotoğraflar birlikte, boş alanlar atlanır', () async {
    final (repo, adapter) = _repo({'POST http://report/api/Reports': _created});
    await repo.create(const NewReport(photos: ['a', 'b'], lat: 39.92, lng: 32.85, description: 'd', categoryCode: 'PARK'));
    expect(adapter.calls, hasLength(1)); // ayrı /images isteği yok
    final form = adapter.calls.single.data as FormData;
    expect(Map.fromEntries(form.fields), {'description': 'd', 'categoryCode': 'PARK', 'latitude': '39.92', 'longitude': '32.85'});
    expect(form.files.map((f) => f.key), ['files', 'files']);
    expect(adapter.calls.single.receiveTimeout, const Duration(seconds: 60));
  });

  test('oluşturma: yanıtta duplicateOf varsa mevcut ihbar döner, yoksa null', () async {
    final (repo, _) = _repo({'POST http://report/api/Reports': _created});
    expect(await repo.create(const NewReport(photos: ['a'], lat: 1, lng: 2, description: 'd')), isNull);

    final (dupRepo, _) = _repo({
      'POST http://report/api/Reports': (201, {
        'id': 'new',
        'duplicateOf': {'id': 'old', 'title': 'Çukur', 'locationText': 'Çankaya', 'createdAt': '2026-12-01T10:00:00Z', 'reportCount': 3},
      }),
    });
    final dup = await dupRepo.create(const NewReport(photos: ['a'], lat: 1, lng: 2, description: 'd'));
    expect(dup?.id, 'old');
    expect(dup?.reportCount, 3);

    // Eksik/yanlış tipli alanlar hata fırlatmaz: ihbar zaten kaydedildi
    final (partial, _) = _repo({
      'POST http://report/api/Reports': (201, {'id': 'new', 'duplicateOf': {'id': 7, 'title': null, 'reportCount': '3'}}),
    });
    final p = await partial.create(const NewReport(photos: ['a'], lat: 1, lng: 2, description: 'd'));
    expect(p?.id, '7');
    expect(p?.reportCount, isNull);
  });

  test('oluşturma: alt kategori gönderilir', () async {
    final (repo, adapter) = _repo({'POST http://report/api/Reports': _created});
    await repo.create(const NewReport(photos: ['a'], lat: 1, lng: 2, description: 'd', categoryCode: 'SIDEWALK', subcategoryCode: 'CURB_DAMAGE'));
    final form = adapter.calls.single.data as FormData;
    expect(Map.fromEntries(form.fields)['subcategoryCode'], 'CURB_DAMAGE');
  });

  test('oluşturma: cevaplar answers alanında JSON olarak gönderilir', () async {
    final (repo, adapter) = _repo({'POST http://report/api/Reports': _created});
    await repo.create(const NewReport(photos: ['a'], lat: 1, lng: 2, description: 'd', categoryCode: 'ROAD_DAMAGE', answers: {'SIZE': 'LARGE', 'BLOCKS_TRAFFIC': 'YES'}));
    final form = adapter.calls.single.data as FormData;
    expect(jsonDecode(Map.fromEntries(form.fields)['answers']!), {'SIZE': 'LARGE', 'BLOCKS_TRAFFIC': 'YES'});
  });

  test('kategoriler: sorular eşlenir; ihbar cevapları metne çevrilir', () async {
    final (repo, _) = _repo({
      'GET http://report/api/Reports/categories': (200, [
        {'code': 'ROAD_DAMAGE', 'name': 'Yol hasarı', 'subcategories': [], 'questions': [
          {'code': 'SIZE', 'text': 'Sorun ne büyüklükte?', 'type': 'SingleChoice', 'options': [{'code': 'SMALL', 'text': 'Küçük'}, {'code': 'LARGE', 'text': 'Büyük'}]},
          {'code': 'BLOCKS_TRAFFIC', 'text': 'Trafiği engelliyor mu?', 'type': 'YesNo', 'options': [{'code': 'YES', 'text': 'Evet'}, {'code': 'NO', 'text': 'Hayır'}]},
        ]},
      ]),
      'GET http://report/api/Reports/mine': (200, [
        {'id': 'a', 'title': 'T', 'description': 'd', 'categoryCode': 'ROAD_DAMAGE', 'latitude': 1, 'longitude': 2, 'status': 'Pending', 'createdAt': '2026-11-01T10:00:00Z', 'answers': {'SIZE': 'LARGE', 'OLD': 'X'}},
      ]),
    });
    final category = (await repo.categories()).single;
    expect(category.questions.map((q) => q.code), ['SIZE', 'BLOCKS_TRAFFIC']);
    final report = (await repo.myReports()).single;
    expect(report.answers, {'SIZE': 'LARGE', 'OLD': 'X'});
    expect(category.answerTexts(report.answers), [('Sorun ne büyüklükte?', 'Büyük')]); // bilinmeyen soru atlanır
  });

  test('kategoriler: alt kategorileriyle eşlenir, ikinci çağrıda istek atılmaz', () async {
    final (repo, adapter) = _repo(_categories);
    final list = await repo.categories();
    expect(list.map((c) => c.code), ['SIDEWALK', 'OTHER']);
    expect(list.first.subcategories.single.name, 'Bordür hasarı');
    await repo.categories();
    expect(adapter.calls, hasLength(1));
  });

  test('liste: kategoriler gelmezse başlıksız ihbar yine listelenir', () async {
    final (repo, _) = _repo({
      'GET http://report/api/Reports/mine': (200, [
        {'id': 'a', 'title': null, 'description': 'Çukur', 'categoryCode': 'SIDEWALK', 'latitude': 39.9, 'longitude': 32.8, 'status': 'Pending', 'createdAt': '2026-11-01T10:00:00Z'},
      ]),
    });
    expect((await repo.myReports()).single.title, 'Çukur');
  });

  test('öneri: File alanında tek fotoğraf, yanıt eşlenir', () async {
    final (repo, adapter) = _repo({
      _suggestUrl: (200, {
        'suggestions': [
          {'code': 'ROAD_DAMAGE', 'name': 'Yol hasarı', 'confidence': 0.845},
          {'code': 'SIDEWALK', 'name': 'Kaldırım', 'confidence': 0.1484},
          {'code': 'WATER_LEAK', 'name': 'Su ve kanalizasyon', 'confidence': 0.004},
        ],
        'isConfident': true,
        'selectedCategory': null,
      }),
    });
    final s = await repo.suggestCategory('a');
    final form = adapter.calls.single.data as FormData;
    expect(form.files.map((f) => f.key), ['File']);
    expect(form.fields, isEmpty);
    expect(s.isConfident, isTrue);
    expect(s.suggestions.map((g) => g.code), ['ROAD_DAMAGE', 'SIDEWALK', 'WATER_LEAK']);
    expect(s.suggestions.first.confidence, 0.845);
    expect(s.matchesImage, isNull);
  });

  test('öneri: CategoryCode gönderilince matchesImage gelir', () async {
    final (repo, adapter) = _repo({
      _suggestUrl: (200, {
        'suggestions': [],
        'isConfident': false,
        'selectedCategory': {'code': 'LIGHTING', 'confidence': 0, 'matchesImage': false},
      }),
    });
    final s = await repo.suggestCategory('a', categoryCode: 'LIGHTING');
    expect(Map.fromEntries((adapter.calls.single.data as FormData).fields), {'CategoryCode': 'LIGHTING'});
    expect(s.matchesImage, isFalse);
  });

  test('öneri: model yoksa (503) NetworkFailure', () async {
    final (repo, _) = _repo({_suggestUrl: (503, null)});
    expect(repo.suggestCategory('a'), throwsA(isA<NetworkFailure>()));
  });

  test('oluşturma: 400 gövdesindeki mesaj ReportRejected ile gelir', () async {
    final (repo, _) = _repo({'POST http://report/api/Reports': (400, 'En az bir fotoğraf gerekli.')});
    await expectLater(
      repo.create(const NewReport(photos: ['a'], lat: 1, lng: 2, description: 'd')),
      throwsA(isA<ReportRejected>().having((e) => e.message, 'message', 'En az bir fotoğraf gerekli.')),
    );
  });

  test('oluşturma: 400 ProblemDetails errors haritasından ilk mesajı alır', () async {
    final (repo, _) = _repo({
      'POST http://report/api/Reports': (400, {'errors': {'Files': ['Dosya en fazla 10 MB olabilir.']}}),
    });
    await expectLater(
      repo.create(const NewReport(photos: ['a'], lat: 1, lng: 2, description: 'd')),
      throwsA(isA<ReportRejected>().having((e) => e.message, 'message', 'Dosya en fazla 10 MB olabilir.')),
    );
  });

  test('oluşturma: sunucu 5xx ya da kapalıysa NetworkFailure', () async {
    final (repo, _) = _repo({'POST http://report/api/Reports': (404, null)});
    expect(repo.create(const NewReport(photos: ['a'], lat: 1, lng: 2, description: 'd')), throwsA(isA<NetworkFailure>()));
  });
}
