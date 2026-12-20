import 'package:akop_mobile/features/auth/data/auth_repository.dart';
import 'package:akop_mobile/features/reports/application/report_providers.dart';
import 'package:akop_mobile/features/reports/data/report_repository.dart';
import 'package:akop_mobile/features/reports/domain/report.dart';
import 'package:akop_mobile/features/reports/presentation/report_card.dart';
import 'package:akop_mobile/features/reports/presentation/report_detail_screen.dart';
import 'package:akop_mobile/features/reports/presentation/report_tracking.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:google_fonts/google_fonts.dart';

Report _report({
  ReportStatus status = ReportStatus.pending,
  ReportPriority? priority,
  ReportRouting? routing,
  String? duplicateOf,
}) =>
    Report(
      id: 'r1',
      title: 'Okul önünde çukur',
      status: status,
      createdAt: DateTime(2026, 12, 10, 9, 5),
      locationText: 'Çankaya, Ankara',
      priority: priority,
      routing: routing,
      duplicateOfReportId: duplicateOf,
    );

const _high = ReportPriority(level: PriorityLevel.high, label: 'Yüksek', reasons: ['Trafiği engelliyor', '3 kişi bildirdi']);
const _cankaya = RoutedOrganization(name: 'Çankaya Belediyesi', departmentName: 'Fen İşleri Müdürlüğü', status: 'Proposed');
const _abb = RoutedOrganization(name: 'Ankara Büyükşehir Belediyesi', departmentName: 'Yol Bakım Dairesi', status: 'Rejected');

Future<void> _timeline(WidgetTester tester, Report r) =>
    tester.pumpWidget(MaterialApp(home: Scaffold(body: SingleChildScrollView(child: StatusTimeline(r)))));

/// Zaman çizelgesindeki bir adımın erişilebilirlik etiketi, ör. "Önceliklendirildi, tamamlandı, Yüksek".
String _step(WidgetTester tester, String title) => tester
    .getSemantics(find.byWidgetPredicate((w) => w is Semantics && (w.properties.label ?? '').startsWith('$title,')))
    .label;

class _Changing extends FakeReportRepository {
  _Changing(this.replies);

  final List<Report> replies;
  int calls = 0;

  @override
  Future<Report> byId(String id) async {
    if (calls >= replies.length) throw NetworkFailure();
    return replies[calls++];
  }
}

void main() {
  setUpAll(() => GoogleFonts.config.allowRuntimeFetching = false);

  group('StatusTimeline', () {
    testWidgets('Unrouted: uygun kurum aranıyor, değerlendirme bekliyor', (tester) async {
      await _timeline(tester, _report(priority: _high, routing: const ReportRouting(state: RoutingState.unrouted)));
      expect(_step(tester, 'İhbar alındı'), 'İhbar alındı, tamamlandı, 10.12.2026 09:05');
      expect(_step(tester, 'Önceliklendirildi'), 'Önceliklendirildi, tamamlandı, Yüksek');
      expect(_step(tester, 'Uygun kurum aranıyor'), 'Uygun kurum aranıyor, sürüyor, Manuel incelemede');
      expect(_step(tester, 'Kurum değerlendirmesi'), 'Kurum değerlendirmesi, bekliyor');
      expect(_step(tester, 'Çözüldü'), 'Çözüldü, bekliyor');
    });

    testWidgets('Proposed: kurum ve birim, değerlendiriliyor', (tester) async {
      await _timeline(tester, _report(priority: _high, routing: const ReportRouting(state: RoutingState.proposed, organizations: [_cankaya, _abb])));
      expect(
        _step(tester, 'Kuruma yönlendirildi'),
        'Kuruma yönlendirildi, tamamlandı, Çankaya Belediyesi · Fen İşleri Müdürlüğü\nAnkara Büyükşehir Belediyesi · Yol Bakım Dairesi (uygun bulmadı)',
      );
      expect(_step(tester, 'Kurum değerlendirmesi'), 'Kurum değerlendirmesi, sürüyor, Değerlendiriliyor');
    });

    testWidgets('Accepted: üstlenen kurum', (tester) async {
      await _timeline(
        tester,
        _report(
          status: ReportStatus.inProgress,
          priority: _high,
          routing: const ReportRouting(
            state: RoutingState.accepted,
            organizations: [RoutedOrganization(name: 'Çankaya Belediyesi', departmentName: 'Fen İşleri Müdürlüğü', status: 'Accepted'), _abb],
            acceptedBy: 'Çankaya Belediyesi',
          ),
        ),
      );
      expect(_step(tester, 'Kuruma yönlendirildi'), 'Kuruma yönlendirildi, tamamlandı, Çankaya Belediyesi · Fen İşleri Müdürlüğü');
      expect(_step(tester, 'Kurum değerlendirmesi'), 'Kurum değerlendirmesi, tamamlandı, Çankaya Belediyesi üstlendi');
      expect(_step(tester, 'Çözüldü'), 'Çözüldü, bekliyor');
    });

    testWidgets('Rejected: kurumlar uygun bulmadı, manuel incelemede', (tester) async {
      await _timeline(tester, _report(priority: _high, routing: const ReportRouting(state: RoutingState.rejected, organizations: [_abb])));
      expect(_step(tester, 'Kurum değerlendirmesi'), 'Kurum değerlendirmesi, inceleniyor, Kurumlar uygun bulmadı, manuel incelemede');
    });

    testWidgets('öncelik ve yönlendirme gelmediyse: önceliklendirme sürüyor, sonrası bekliyor', (tester) async {
      await _timeline(tester, _report());
      expect(_step(tester, 'Önceliklendirildi'), 'Önceliklendirildi, sürüyor');
      expect(_step(tester, 'Kuruma yönlendirilecek'), 'Kuruma yönlendirilecek, bekliyor');
    });

    testWidgets('çözülen ihbarda tüm adımlar tamamlanır', (tester) async {
      await _timeline(tester, _report(status: ReportStatus.resolved, priority: _high, routing: const ReportRouting(state: RoutingState.accepted, acceptedBy: 'ASKİ')));
      for (final title in ['İhbar alındı', 'Önceliklendirildi', 'Kuruma yönlendirildi', 'Kurum değerlendirmesi', 'Çözüldü']) {
        expect(_step(tester, title), contains('tamamlandı'));
      }
    });
  });

  group('fromJson hoşgörülü', () {
    test('alan yoksa ya da tipi bozuksa null', () {
      expect(ReportPriority.fromJson(null), isNull);
      expect(ReportPriority.fromJson('Yüksek'), isNull);
      expect(ReportPriority.fromJson({'level': 'Bilinmeyen'}), isNull);
      expect(ReportRouting.fromJson(null), isNull);
      expect(ReportRouting.fromJson({'state': 42}), isNull);
    });

    test('eksik alt alanlar varsayılana düşer, bozuk elemanlar atlanır', () {
      final p = ReportPriority.fromJson({'level': 'critical', 'reasons': 'tek metin'})!;
      expect(p.level, PriorityLevel.critical);
      expect(p.label, 'Acil');
      expect(p.reasons, isEmpty);

      final r = ReportRouting.fromJson({
        'state': 'Proposed',
        'organizations': [
          {'name': 'Çankaya Belediyesi', 'departmentName': 5},
          {'departmentName': 'adsız'},
          'bozuk',
        ],
        'acceptedBy': {'name': 'ASKİ'},
      })!;
      expect(r.state, RoutingState.proposed);
      expect(r.organizations.single.name, 'Çankaya Belediyesi');
      expect(r.organizations.single.departmentName, isNull);
      expect(r.acceptedBy, 'ASKİ');
    });
  });

  test('kurum özeti', () {
    expect(routingSummary(const ReportRouting(state: RoutingState.unrouted)), 'Uygun kurum aranıyor');
    expect(routingSummary(const ReportRouting(state: RoutingState.proposed, organizations: [_cankaya, _abb])), 'Çankaya Belediyesi değerlendiriyor');
    expect(
      routingSummary(const ReportRouting(state: RoutingState.proposed, organizations: [_cankaya, RoutedOrganization(name: 'ABB', status: 'Proposed')])),
      'Çankaya Belediyesi ve 1 kurum daha değerlendiriyor',
    );
    expect(routingSummary(const ReportRouting(state: RoutingState.accepted, acceptedBy: 'ASKİ')), 'ASKİ üstlendi');
    expect(routingSummary(const ReportRouting(state: RoutingState.rejected)), 'Kurumlar uygun bulmadı, manuel incelemede');
  });

  testWidgets('kart: öncelik çipi ve tek satır kurum bilgisi', (tester) async {
    await tester.pumpWidget(ProviderScope(
      overrides: [reportRepositoryProvider.overrideWithValue(FakeReportRepository())],
      child: MaterialApp(
        home: Scaffold(
          body: ReportCard(report: _report(priority: _high, routing: const ReportRouting(state: RoutingState.proposed, organizations: [_cankaya]))),
        ),
      ),
    ));
    expect(find.text('Yüksek'), findsOneWidget);
    expect(find.text('Çankaya Belediyesi değerlendiriyor'), findsOneWidget);
  });

  group('detay ekranı', () {
    Future<_Changing> open(WidgetTester tester, Report initial, List<Report> replies) async {
      tester.view.physicalSize = const Size(390 * 3, 844 * 3);
      tester.view.devicePixelRatio = 3;
      addTearDown(tester.view.reset);
      final repo = _Changing(replies);
      await tester.pumpWidget(ProviderScope(
        overrides: [reportRepositoryProvider.overrideWithValue(repo)],
        child: MaterialApp(home: ReportDetailScreen(report: initial)),
      ));
      return repo;
    }

    testWidgets('listedeki veriyle hemen açılır, API yanıtıyla yenilenir; aşağı çekince yeniden ister', (tester) async {
      final proposed = _report(priority: _high, routing: const ReportRouting(state: RoutingState.proposed, organizations: [_cankaya]));
      final accepted = _report(
        status: ReportStatus.inProgress,
        priority: _high,
        routing: const ReportRouting(state: RoutingState.accepted, organizations: [_cankaya], acceptedBy: 'Çankaya Belediyesi'),
      );
      final repo = await open(tester, _report(), [proposed, accepted]);

      // İlk kare: listeden gelen veri (öncelik yok)
      expect(find.text('Okul önünde çukur'), findsOneWidget);
      expect(find.text('Öncelik: Yüksek'), findsNothing);

      await tester.pumpAndSettle();
      expect(repo.calls, 1);
      expect(find.text('Öncelik: Yüksek'), findsOneWidget);
      expect(find.text('• Trafiği engelliyor'), findsOneWidget);
      expect(find.text('Değerlendiriliyor'), findsOneWidget);

      await tester.fling(find.byType(ListView), const Offset(0, 400), 1000);
      await tester.pumpAndSettle();
      expect(repo.calls, 2);
      expect(find.text('Çankaya Belediyesi üstlendi'), findsOneWidget);
      expect(find.text('Devam eden'), findsOneWidget);
    });

    testWidgets('yenileme başarısızsa eldeki veri kalır ve uyarı çıkar', (tester) async {
      final proposed = _report(priority: _high, routing: const ReportRouting(state: RoutingState.proposed, organizations: [_cankaya]));
      await open(tester, _report(), [proposed]);
      await tester.pumpAndSettle();

      await tester.fling(find.byType(ListView), const Offset(0, 400), 1000);
      await tester.pumpAndSettle();
      expect(find.text('Öncelik: Yüksek'), findsOneWidget);
      expect(find.text('İhbar güncellenemedi. Bağlantınızı kontrol edin.'), findsOneWidget);
    });

    testWidgets('bağlı ihbarda ana ihbar notu', (tester) async {
      await open(tester, _report(duplicateOf: 'ana'), []);
      await tester.pumpAndSettle();
      expect(find.text('Bu sorun daha önce bildirildi; süreç ana ihbar üzerinden ilerliyor.'), findsOneWidget);
    });
  });

  test('sahte repo her yönlendirme durumu için örnek döner', () async {
    final states = FakeReportRepository.samples().map((r) => r.routing?.state).toSet();
    expect(states, containsAll(RoutingState.values));
    expect((await FakeReportRepository().byId('ornek-2')).routing?.state, RoutingState.proposed);
  });
}
