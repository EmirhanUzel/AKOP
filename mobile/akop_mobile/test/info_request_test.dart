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

final _open = InfoRequest(
  id: 'i1',
  question: 'Çukurun derinliği ne kadar?',
  organizationName: 'Çankaya Belediyesi',
  createdAt: DateTime(2026, 12, 18, 10),
);
final _answered = InfoRequest(
  id: 'i1',
  question: _open.question,
  organizationName: _open.organizationName,
  createdAt: _open.createdAt,
  answer: 'Yaklaşık 20 cm',
  answeredAt: DateTime(2026, 12, 18, 12, 30),
);

Report _report({
  ReportStatus status = ReportStatus.pending,
  RoutingState? state = RoutingState.proposed,
  List<InfoRequest> info = const [],
}) =>
    Report(
      id: 'r1',
      title: 'Yolda çukur',
      status: status,
      createdAt: DateTime(2026, 12, 17),
      locationText: 'Çankaya, Ankara',
      priority: const ReportPriority(level: PriorityLevel.high, label: 'Yüksek'),
      routing: state == null ? null : ReportRouting(state: state),
      infoRequests: info,
    );

/// İlk yanıt denemesinde [rejection] fırlatır; başarılı yanıttan sonra ihbar yanıtlanmış döner.
class _Repo extends FakeReportRepository {
  _Repo({this.rejection});

  ReportRejected? rejection;
  final answers = <(String, String, String, List<String>)>[];
  int byIdCalls = 0;

  @override
  Future<Report> byId(String id) async {
    byIdCalls++;
    return _report(info: [answers.isEmpty ? _open : _answered]);
  }

  @override
  Future<void> answerInfoRequest(String reportId, String requestId, String answer, List<String> photos) async {
    if (rejection case final r?) {
      rejection = null;
      throw r;
    }
    answers.add((reportId, requestId, answer, photos));
  }
}

Future<void> _pump(WidgetTester tester, _Repo repo, Widget child) async {
  tester.view.physicalSize = const Size(390 * 3, 844 * 3);
  tester.view.devicePixelRatio = 3;
  addTearDown(tester.view.reset);
  await tester.pumpWidget(ProviderScope(overrides: [reportRepositoryProvider.overrideWithValue(repo)], child: MaterialApp(home: child)));
  await tester.pumpAndSettle();
}

void main() {
  setUpAll(() => GoogleFonts.config.allowRuntimeFetching = false);

  test('rozet durumu: ek bilgi ve manuel inceleme sunucu durumundan önce gelir, çözülen hep çözülendir', () {
    expect(_report().stage, ReportStage.pending);
    expect(_report(state: null).stage, ReportStage.pending);
    expect(_report(state: RoutingState.unrouted).stage, ReportStage.manualReview);
    expect(_report(state: RoutingState.rejected).stage, ReportStage.manualReview);
    expect(_report(state: RoutingState.rejected, info: [_open]).stage, ReportStage.awaitingInfo);
    expect(_report(info: [_answered]).stage, ReportStage.pending);
    expect(_report(status: ReportStatus.inProgress, info: [_open]).stage, ReportStage.awaitingInfo);
    expect(_report(status: ReportStatus.inProgress).stage, ReportStage.inProgress);
    expect(_report(status: ReportStatus.resolved, info: [_open]).stage, ReportStage.resolved);
  });

  test('fromJson: yanıtlı ve açık talep; eksik alanlı talep atlanır', () {
    final json = {'id': 'i1', 'question': 'Soru?', 'organizationName': 'ASKİ', 'createdAt': '2026-12-18T10:00:00Z', 'answer': null, 'answeredAt': null};
    expect(InfoRequest.fromJson(json)!.isOpen, isTrue);
    final answered = InfoRequest.fromJson({...json, 'answer': 'Evet', 'answeredAt': '2026-12-18T11:00:00Z', 'answerImageUrls': ['/a', 3]})!;
    expect(answered.isOpen, isFalse);
    expect(answered.answerImageUrls, ['/a']);
    expect(InfoRequest.fromJson({...json, 'createdAt': 'bozuk'}), isNull);
    expect(InfoRequest.fromJson('bozuk'), isNull);
  });

  testWidgets('kart: ek bilgi bekleyen ihbarda rozet ve kurum satırı, taşma yok', (tester) async {
    await _pump(tester, _Repo(), Scaffold(body: ReportCard(report: _report(info: [_open]))));
    expect(find.text('Ek bilgi bekleniyor'), findsOneWidget);
    expect(find.text('Çankaya Belediyesi sizden ek bilgi istiyor'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });

  testWidgets('zaman çizelgesinde ek bilgi adımı', (tester) async {
    Future<void> show(Report r) => tester.pumpWidget(MaterialApp(home: Scaffold(body: SingleChildScrollView(child: StatusTimeline(r)))));
    await show(_report());
    expect(find.textContaining('Ek bilgi'), findsNothing);
    await show(_report(info: [_open]));
    expect(find.text('Ek bilgi istendi'), findsOneWidget);
    expect(find.text('Çankaya Belediyesi yanıtınızı bekliyor'), findsOneWidget);
    await show(_report(info: [_answered]));
    expect(find.text('Ek bilgi yanıtlandı'), findsOneWidget);
    expect(find.text('18.12.2026 12:30'), findsOneWidget);
  });

  testWidgets('yanıt gönderilir: boş metin gönderilemez, sonra soru ve yanıt geçmişte görünür', (tester) async {
    final repo = _Repo();
    await _pump(tester, repo, ReportDetailScreen(report: _report(info: [_open])));
    await tester.tap(find.text('Yanıtla'));
    await tester.pumpAndSettle();

    final send = find.widgetWithText(FilledButton, 'Yanıtı gönder');
    expect(tester.widget<FilledButton>(send).onPressed, isNull);
    await tester.enterText(find.byType(TextField), '  Yaklaşık 20 cm ');
    await tester.pump();
    await tester.ensureVisible(send);
    await tester.tap(send);
    await tester.pumpAndSettle();

    expect(repo.answers.single.$1, 'r1');
    expect(repo.answers.single.$2, 'i1');
    expect(repo.answers.single.$3, 'Yaklaşık 20 cm');
    expect(find.text('Yanıtınız Çankaya Belediyesi kurumuna iletildi.'), findsOneWidget);
    expect(find.text('Yanıtla'), findsNothing);
    expect(find.text('Onay bekleyen'), findsOneWidget);
    await tester.scrollUntilVisible(find.text('Yaklaşık 20 cm'), 200, scrollable: find.byType(Scrollable).first);
    expect(find.text('Ek bilgi yanıtlarınız'), findsOneWidget);
  });

  testWidgets('sunucu reddederse nedeni formda kalır ve metin silinmez', (tester) async {
    final repo = _Repo(rejection: ReportRejected('Bu talep zaten yanıtlandı.'));
    await _pump(tester, repo, ReportDetailScreen(report: _report(info: [_open])));
    await tester.tap(find.text('Yanıtla'));
    await tester.pumpAndSettle();
    await tester.enterText(find.byType(TextField), 'Yanıt');
    await tester.pump();
    await tester.ensureVisible(find.text('Yanıtı gönder'));
    await tester.tap(find.text('Yanıtı gönder'));
    await tester.pumpAndSettle();
    expect(find.text('Bu talep zaten yanıtlandı.'), findsOneWidget);
    expect(find.text('Yanıt'), findsOneWidget);
    expect(repo.answers, isEmpty);
  });

  testWidgets('uygulama öne gelince ihbar yeniden istenir', (tester) async {
    final repo = _Repo();
    await _pump(tester, repo, ReportDetailScreen(report: _report()));
    expect(repo.byIdCalls, 1);
    for (final s in [AppLifecycleState.inactive, AppLifecycleState.hidden, AppLifecycleState.paused, AppLifecycleState.hidden, AppLifecycleState.inactive, AppLifecycleState.resumed]) {
      tester.binding.handleAppLifecycleStateChanged(s);
    }
    await tester.pumpAndSettle();
    expect(repo.byIdCalls, 2);
  });
}
