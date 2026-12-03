import 'dart:io';

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../../../core/theme/app_colors.dart';
import '../../application/draft_controller.dart';
import '../../application/report_providers.dart';
import '../../data/report_repository.dart';
import '../../domain/report.dart';
import '../../domain/report_category.dart';
import '../report_map.dart';
import 'step_scaffold.dart';

/// C-07 İhbar 4/4: Özet ve gönder
class SummaryStep extends ConsumerStatefulWidget {
  const SummaryStep({super.key});

  @override
  ConsumerState<SummaryStep> createState() => _SummaryStepState();
}

class _SummaryStepState extends ConsumerState<SummaryStep> {
  /// Özetten [steps] adım geri dönüp ilgili adımı açar.
  void _edit(int steps) {
    final nav = Navigator.of(context);
    var n = 0;
    nav.popUntil((_) => n++ >= steps);
  }

  bool _sending = false;

  /// Başarıda taslak silinir ve ana sayfaya dönülür; hatada taslak korunur.
  Future<void> _send() async {
    setState(() => _sending = true);
    final messenger = ScaffoldMessenger.of(context);
    DuplicateOf? duplicate;
    try {
      duplicate = await ref.read(reportRepositoryProvider).create(ref.read(draftProvider).toNewReport());
    } on Exception catch (e) {
      if (mounted) setState(() => _sending = false);
      final text = e is ReportRejected ? e.message : 'İhbar gönderilemedi. Bağlantınızı kontrol edip tekrar deneyin.';
      messenger.showSnackBar(SnackBar(content: Text(text)));
      return;
    }
    if (!mounted) return;
    ref.read(draftProvider.notifier).reset();
    ref.invalidate(myReportsProvider);
    if (duplicate != null) {
      await showDialog<void>(context: context, builder: (_) => DuplicateDialog(duplicate!));
      if (!mounted) return;
    }
    context.go('/');
    if (duplicate == null) messenger.showSnackBar(const SnackBar(content: Text('İhbarınız gönderildi.')));
  }

  @override
  Widget build(BuildContext context) {
    final draft = ref.watch(draftProvider);
    final cat = categoryOf(ref.watch(reportCategoriesProvider).value, draft.categoryCode);
    final sub = cat?.subcategories.where((s) => s.code == draft.subcategoryCode).firstOrNull;
    final title = draft.title.trim();
    return StepScaffold(
      step: 4,
      label: 'Özet',
      buttonLabel: 'Gönder',
      buttonIcon: Icons.send_outlined,
      busy: _sending,
      onNext: _send,
      child: ListView(
        padding: const EdgeInsets.fromLTRB(16, 4, 16, 16),
        children: [
          Text('İhbarınızı kontrol edin', style: Theme.of(context).textTheme.headlineSmall?.copyWith(color: AppColors.navy, fontWeight: FontWeight.w700)),
          const SizedBox(height: 16),
          _SummaryCard(
            title: 'Fotoğraflar',
            onEdit: () => _edit(3),
            child: Wrap(
              spacing: 8,
              runSpacing: 8,
              children: [
                for (final p in draft.photos)
                  ClipRRect(borderRadius: BorderRadius.circular(8), child: Image.file(File(p), width: 80, height: 80, fit: BoxFit.cover)),
              ],
            ),
          ),
          const SizedBox(height: 12),
          _SummaryCard(
            title: 'Konum',
            onEdit: () => _edit(2),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                StaticReportMap(center: draft.location ?? defaultLocation, height: 120),
                const SizedBox(height: 8),
                Row(
                  children: [
                    const Icon(Icons.place_outlined, size: 18),
                    const SizedBox(width: 6),
                    Text(
                      '${(draft.location ?? defaultLocation).latitude.toStringAsFixed(5)}, ${(draft.location ?? defaultLocation).longitude.toStringAsFixed(5)}',
                      style: const TextStyle(fontWeight: FontWeight.w700),
                    ),
                  ],
                ),
                if (draft.locationDescription.trim().isNotEmpty)
                  Padding(padding: const EdgeInsets.only(top: 4), child: Text(draft.locationDescription.trim(), style: const TextStyle(color: AppColors.textSecondary))),
              ],
            ),
          ),
          const SizedBox(height: 12),
          _SummaryCard(
            title: 'Açıklama',
            onEdit: () => _edit(1),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                if (title.isNotEmpty) Padding(padding: const EdgeInsets.only(bottom: 4), child: Text(title, style: const TextStyle(fontWeight: FontWeight.w700))),
                Text(draft.description.trim(), style: const TextStyle(color: AppColors.textSecondary)),
                if (cat != null) ...[
                  const SizedBox(height: 8),
                  Chip(
                    avatar: Icon(cat.icon, size: 16, color: AppColors.navy),
                    label: Text(sub == null ? cat.name : '${cat.name} · ${sub.name}'),
                    backgroundColor: AppColors.neutralBg,
                    side: BorderSide.none,
                    shape: const StadiumBorder(),
                    labelStyle: const TextStyle(fontSize: 12, fontWeight: FontWeight.w600),
                  ),
                  for (final (q, a) in cat.answerTexts(draft.answers))
                    Padding(padding: const EdgeInsets.only(top: 4), child: Text('$q $a', style: const TextStyle(color: AppColors.textSecondary))),
                ],
              ],
            ),
          ),
          const SizedBox(height: 16),
          const Row(
            children: [
              Icon(Icons.lock_outline, size: 18, color: AppColors.textSecondary),
              SizedBox(width: 8),
              Expanded(child: Text('Adınız ve iletişim bilgileriniz kurumlara gösterilmez.', style: TextStyle(fontSize: 13, color: AppColors.textSecondary))),
            ],
          ),
        ],
      ),
    );
  }
}

/// Yeni ihbar mevcut bir ihbara bağlandığında gösterilir.
class DuplicateDialog extends StatelessWidget {
  const DuplicateDialog(this.report, {super.key});

  final DuplicateOf report;

  @override
  Widget build(BuildContext context) {
    final others = (report.reportCount ?? 1) - 1;
    return AlertDialog(
      icon: const Icon(Icons.link, color: AppColors.navy),
      title: const Text('Bu sorun zaten bildirilmiş'),
      content: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const Text('İhbarınız aynı sorunu bildiren mevcut kayda bağlandı. Gelişmeleri İhbarlarım sayfasından takip edebilirsiniz.'),
          const SizedBox(height: 12),
          if (report.title.isNotEmpty) Text(report.title, style: const TextStyle(fontWeight: FontWeight.w700)),
          if (report.locationText.isNotEmpty) Text(report.locationText, style: const TextStyle(color: AppColors.textSecondary)),
          if (others > 0) Padding(padding: const EdgeInsets.only(top: 8), child: Text('Sizinle birlikte $others kişi daha bildirdi.', style: const TextStyle(fontSize: 13))),
        ],
      ),
      actions: [TextButton(onPressed: () => Navigator.of(context).pop(), child: const Text('Tamam'))],
    );
  }
}

class _SummaryCard extends StatelessWidget {
  const _SummaryCard({required this.title, required this.onEdit, required this.child});

  final String title;
  final VoidCallback onEdit;
  final Widget child;

  @override
  Widget build(BuildContext context) {
    return Container(
      width: double.infinity,
      padding: const EdgeInsets.all(16),
      decoration: BoxDecoration(color: AppColors.surface, borderRadius: BorderRadius.circular(12), border: Border.all(color: AppColors.border)),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              Expanded(child: Text(title, style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w600))),
              TextButton(onPressed: onEdit, child: const Text('Düzenle')),
            ],
          ),
          const SizedBox(height: 4),
          child,
        ],
      ),
    );
  }
}
