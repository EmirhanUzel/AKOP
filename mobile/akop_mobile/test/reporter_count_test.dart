import 'package:akop_mobile/features/reports/application/report_providers.dart';
import 'package:akop_mobile/features/reports/data/report_repository.dart';
import 'package:akop_mobile/features/reports/domain/report.dart';
import 'package:akop_mobile/features/reports/presentation/report_card.dart';
import 'package:akop_mobile/features/reports/presentation/report_detail_screen.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:google_fonts/google_fonts.dart';

Report _report(int count) => Report(
      id: 'r1',
      title: 'Çukur',
      status: ReportStatus.pending,
      createdAt: DateTime(2026, 12, 1),
      locationText: 'Çankaya',
      reportCount: count,
    );

Future<void> _pump(WidgetTester tester, Widget home) => tester.pumpWidget(ProviderScope(
      overrides: [reportRepositoryProvider.overrideWithValue(FakeReportRepository())],
      child: MaterialApp(home: home),
    ));

void main() {
  setUpAll(() => GoogleFonts.config.allowRuntimeFetching = false);

  testWidgets('kart: başkaları da bildirdiyse "+N kişi daha bildirdi" yazar', (tester) async {
    await _pump(tester, Scaffold(body: ReportCard(report: _report(5))));
    expect(find.text('+4 kişi daha bildirdi'), findsOneWidget);
  });

  testWidgets('kart: yalnızca kullanıcı bildirdiyse satır yok', (tester) async {
    await _pump(tester, Scaffold(body: ReportCard(report: _report(1))));
    expect(find.textContaining('kişi daha bildirdi'), findsNothing);
  });

  testWidgets('detay: bildiren sayısını gösterir', (tester) async {
    await _pump(tester, ReportDetailScreen(report: _report(3)));
    expect(find.text('+2 kişi daha bildirdi'), findsOneWidget);
  });
}
