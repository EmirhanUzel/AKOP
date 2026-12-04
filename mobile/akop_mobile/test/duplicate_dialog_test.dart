import 'package:akop_mobile/features/reports/domain/report.dart';
import 'package:akop_mobile/features/reports/presentation/new_report/summary_step.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

Future<void> _show(WidgetTester tester, DuplicateOf d) =>
    tester.pumpWidget(MaterialApp(home: Scaffold(body: DuplicateDialog(d))));

void main() {
  testWidgets('benzer ihbar penceresi mevcut ihbarı ve bildiren sayısını gösterir', (tester) async {
    await _show(tester, const DuplicateOf(id: 'r1', title: 'Okul önünde çukur', locationText: 'Çankaya', reportCount: 3));
    expect(find.text('Bu sorun zaten bildirilmiş'), findsOneWidget);
    expect(find.text('Okul önünde çukur'), findsOneWidget);
    expect(find.text('Çankaya'), findsOneWidget);
    expect(find.text('Sizinle birlikte 2 kişi daha bildirdi.'), findsOneWidget);
  });

  testWidgets('sayı gelmezse "kişi daha" satırı gösterilmez', (tester) async {
    await _show(tester, const DuplicateOf(id: 'r1'));
    expect(find.text('Bu sorun zaten bildirilmiş'), findsOneWidget);
    expect(find.textContaining('kişi daha'), findsNothing);
  });
}
