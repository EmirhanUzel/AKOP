import 'dart:convert';

import 'package:akop_mobile/features/reports/application/report_providers.dart';
import 'package:akop_mobile/features/reports/data/report_repository.dart';
import 'package:akop_mobile/features/work_orders/application/work_order_providers.dart';
import 'package:akop_mobile/features/work_orders/data/work_order_repository.dart';
import 'package:akop_mobile/features/work_orders/domain/work_order.dart';
import 'package:akop_mobile/features/work_orders/presentation/task_detail_screen.dart';
import 'package:akop_mobile/features/work_orders/presentation/tasks_screen.dart';
import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';

const _next = {
  WorkOrderStatus.assigned: [WorkOrderStatus.inProgress, WorkOrderStatus.created, WorkOrderStatus.cancelled],
  WorkOrderStatus.inProgress: [WorkOrderStatus.completed, WorkOrderStatus.onHold, WorkOrderStatus.assigned, WorkOrderStatus.cancelled],
  WorkOrderStatus.onHold: [WorkOrderStatus.inProgress, WorkOrderStatus.cancelled],
};

WorkOrder _order(WorkOrderStatus status, {String id = 'w1', String title = 'Çukur onarımı', DateTime? dueAt, bool overdue = false}) => WorkOrder(
      id: id,
      reportId: 'r1',
      title: title,
      status: status,
      createdAt: DateTime(2026, 12, 27),
      dueAt: dueAt,
      isOverdue: overdue,
      nextStatuses: _next[status] ?? const [],
    );

class _Repo implements WorkOrderRepository {
  _Repo(this.order, {this.rejection});

  WorkOrder order;
  WorkOrderRejected? rejection;
  final moves = <(WorkOrderStatus, String?)>[];
  final notes = <String>[];

  @override
  Future<List<WorkOrder>> mine() async => [order];

  @override
  Future<WorkOrder> byId(String id) async => order;

  @override
  Future<void> changeStatus(String id, WorkOrderStatus status, {String? note}) async {
    if (rejection case final r?) throw r;
    moves.add((status, note));
    order = _order(status);
  }

  @override
  Future<void> addNote(String id, String note) async => notes.add(note);

  @override
  Future<WorkPlace?> place(String reportId) async => null;
}

Future<void> _pump(WidgetTester tester, Widget child, {_Repo? repo, List<WorkOrder>? list}) async {
  tester.view.physicalSize = const Size(390 * 3, 844 * 3);
  tester.view.devicePixelRatio = 3;
  addTearDown(tester.view.reset);
  await tester.pumpWidget(ProviderScope(
    overrides: [
      reportRepositoryProvider.overrideWithValue(FakeReportRepository()),
      if (repo != null) workOrderRepositoryProvider.overrideWithValue(repo),
      if (list != null) myWorkOrdersProvider.overrideWith((ref) async => list),
    ],
    child: MaterialApp(home: child),
  ));
  await tester.pumpAndSettle();
}

class _Adapter implements HttpClientAdapter {
  _Adapter(this.routes);

  final Map<String, (int, Object?)> routes;
  final bodies = <Object?>[];

  @override
  Future<ResponseBody> fetch(RequestOptions options, Stream<List<int>>? body, Future<void>? cancel) async {
    bodies.add(options.data);
    final r = routes['${options.method} ${options.uri}']!;
    final text = r.$2 is String;
    return ResponseBody.fromString(text ? r.$2! as String : jsonEncode(r.$2), r.$1, headers: {
      Headers.contentTypeHeader: [text ? 'text/plain' : 'application/json'],
    });
  }

  @override
  void close({bool force = false}) {}
}

(ApiWorkOrderRepository, _Adapter) _api(Map<String, (int, Object?)> routes) {
  final adapter = _Adapter(routes);
  final dio = Dio(BaseOptions(validateStatus: (s) => s != null && s < 500))..httpClientAdapter = adapter;
  return (ApiWorkOrderRepository(dio, 'http://work', 'http://report'), adapter);
}

void main() {
  group('API', () {
    test('iş emri ve geçmişi okunur; tanınmayan durum geçişi atlanır', () async {
      final (repo, _) = _api({
        'GET http://work/api/WorkOrders/w1': (200, {
          'id': 'w1', 'reportId': 'r1', 'title': 'Onarım', 'status': 'OnHold', 'createdAt': '2026-12-27T09:00:00Z', 'dueAt': null, 'isOverdue': true,
          'nextStatuses': ['InProgress', 'Yeni'],
          'events': [{'type': 'StatusChanged', 'fromStatus': 'InProgress', 'toStatus': 'OnHold', 'note': 'Malzeme yok', 'createdAt': '2026-12-27T10:00:00Z'}],
        }),
      });
      final o = await repo.byId('w1');
      expect(o.status, WorkOrderStatus.onHold);
      expect(o.isOverdue, isTrue);
      expect(o.nextStatuses, [WorkOrderStatus.inProgress]);
      expect(o.events.single.title, 'Sahada → Beklemede');
      expect(o.events.single.note, 'Malzeme yok');
    });

    test('durum sunucudaki adıyla gider, sunucunun reddi mesajıyla döner', () async {
      final (repo, adapter) = _api({'POST http://work/api/WorkOrders/w1/status': (409, 'İş emri bu duruma geçemez.')});
      await expectLater(
        repo.changeStatus('w1', WorkOrderStatus.inProgress),
        throwsA(isA<WorkOrderRejected>().having((e) => e.message, 'message', 'İş emri bu duruma geçemez.')),
      );
      expect(adapter.bodies.single, {'status': 'InProgress'});
    });

    test('iş yeri havuzdaki ihbardan gelir, havuzda yoksa null', () async {
      final (repo, _) = _api({
        'GET http://report/api/Reports/pool': (200, [
          {'id': 'r1', 'description': 'Derin', 'locationDescription': 'Okul önü', 'district': 'Çankaya', 'city': 'Ankara', 'latitude': 39.9, 'longitude': 32.8, 'imageUrls': ['/a']},
        ]),
      });
      final place = await repo.place('r1');
      expect(place!.address, 'Okul önü, Çankaya, Ankara');
      expect(place.imageUrls, ['/a']);
      expect(await repo.place('yok'), isNull);
    });
  });

  testWidgets('liste: açık işler bitişe göre sıralı, kapananlar ayrı, geciken işaretli', (tester) async {
    await _pump(tester, const TasksScreen(), list: [
      _order(WorkOrderStatus.completed, id: 'a', title: 'Biten'),
      _order(WorkOrderStatus.assigned, id: 'b', title: 'Zamansız'),
      _order(WorkOrderStatus.inProgress, id: 'c', title: 'Yarınki', dueAt: DateTime(2026, 12, 29)),
      _order(WorkOrderStatus.assigned, id: 'd', title: 'Geciken', dueAt: DateTime(2026, 12, 26, 9), overdue: true),
    ]);
    expect(find.text('Açık işler (3)'), findsOneWidget);
    expect(find.text('Kapananlar (1)'), findsOneWidget);
    expect(find.text('Gecikti: 26.12.2026 09:00'), findsOneWidget);
    double y(String t) => tester.getTopLeft(find.text(t)).dy;
    expect([y('Geciken'), y('Yarınki'), y('Zamansız'), y('Biten')], orderedEquals([y('Geciken'), y('Yarınki'), y('Zamansız'), y('Biten')]..sort()));
  });

  testWidgets('işe başlar, neden yazarak bekletir, devam eder ve tamamlar', (tester) async {
    final repo = _Repo(_order(WorkOrderStatus.assigned));
    await _pump(tester, TaskDetailScreen(initial: repo.order), repo: repo);
    expect(find.text('Beklet'), findsNothing);

    await tester.tap(find.text('İşe başla'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Beklet'));
    await tester.pumpAndSettle();
    final save = find.widgetWithText(FilledButton, 'Beklet');
    expect(tester.widget<FilledButton>(save).onPressed, isNull);
    await tester.enterText(find.byType(TextField), ' Malzeme yok ');
    await tester.pump();
    await tester.tap(save);
    await tester.pumpAndSettle();

    await tester.tap(find.text('Devam et'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Tamamla'));
    await tester.pumpAndSettle();
    expect(find.textContaining('İhbar da çözüldü'), findsOneWidget);
    await tester.tap(find.widgetWithText(FilledButton, 'Tamamla').last);
    await tester.pumpAndSettle();

    expect(repo.moves, [
      (WorkOrderStatus.inProgress, null),
      (WorkOrderStatus.onHold, 'Malzeme yok'),
      (WorkOrderStatus.inProgress, null),
      (WorkOrderStatus.completed, null),
    ]);
    expect(find.text('Not ekle'), findsNothing);
  });

  testWidgets('sunucu reddederse nedeni gösterilir ve durum değişmez', (tester) async {
    final repo = _Repo(_order(WorkOrderStatus.assigned), rejection: WorkOrderRejected('İş emri bulunamadı.'));
    await _pump(tester, TaskDetailScreen(initial: repo.order), repo: repo);
    await tester.tap(find.text('İşe başla'));
    await tester.pumpAndSettle();
    expect(find.text('İş emri bulunamadı.'), findsOneWidget);
    expect(find.text('İşe başla'), findsOneWidget);
  });
}
