import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/theme/app_colors.dart';
import '../application/report_providers.dart';
import '../domain/report.dart';
import '../domain/report_category.dart';
import 'report_tracking.dart';

/// "Az önce", "5 dk önce", "3 saat önce", "2 gün önce".
String relativeTime(DateTime time, DateTime now) {
  final diff = now.difference(time);
  if (diff.inMinutes < 1) return 'Az önce';
  if (diff.inHours < 1) return '${diff.inMinutes} dk önce';
  if (diff.inDays < 1) return '${diff.inHours} saat önce';
  return '${diff.inDays} gün önce';
}

class ReportCard extends ConsumerWidget {
  const ReportCard({super.key, required this.report, this.onTap});

  final Report report;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final category = categoryOf(ref.watch(reportCategoriesProvider).value, report.categoryCode);
    final awaitingInfo = report.stage == ReportStage.awaitingInfo;
    final summaryColor = awaitingInfo ? AppColors.warning : AppColors.textSecondary;
    return Material(
      color: AppColors.surface,
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12), side: const BorderSide(color: AppColors.border)),
      child: InkWell(
        onTap: onTap,
        customBorder: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12)),
        child: Padding(
          padding: const EdgeInsets.all(16),
          child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          _Thumb(path: report.imageUrls.firstOrNull, icon: category?.icon ?? Icons.assignment_outlined),
          const SizedBox(width: 12),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text(report.title, style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w600)),
                // Başlıksız ihbarda başlık zaten kategori adıdır; ikinci kez yazılmaz
                if (category != null && category.name != report.title) ...[
                  const SizedBox(height: 2),
                  Text(category.name, style: const TextStyle(color: AppColors.textSecondary, fontSize: 13)),
                ],
                const SizedBox(height: 8),
                Row(
                  children: [
                    const Icon(Icons.place_outlined, size: 16, color: AppColors.textSecondary),
                    const SizedBox(width: 4),
                    Expanded(child: Text(report.locationText, style: const TextStyle(color: AppColors.textSecondary, fontSize: 13))),
                  ],
                ),
                if (report.reportCount > 1) ...[const SizedBox(height: 4), ReporterCount(report.reportCount)],
                if (trackingSummary(report) case final summary?) ...[
                  const SizedBox(height: 4),
                  Row(
                    children: [
                      Icon(awaitingInfo ? Icons.help_outline : Icons.account_balance_outlined, size: 16, color: summaryColor),
                      const SizedBox(width: 4),
                      Expanded(
                        child: Text(
                          summary,
                          maxLines: awaitingInfo ? 2 : 1,
                          overflow: TextOverflow.ellipsis,
                          style: TextStyle(color: summaryColor, fontSize: 13, fontWeight: awaitingInfo ? FontWeight.w600 : null),
                        ),
                      ),
                    ],
                  ),
                ],
                const SizedBox(height: 12),
                Row(
                  children: [
                    // Uzun durum adında ("Ek bilgi bekleniyor") öncelik çipi alt satıra iner
                    Expanded(
                      child: Wrap(
                        spacing: 6,
                        runSpacing: 4,
                        crossAxisAlignment: WrapCrossAlignment.center,
                        children: [
                          StatusBadge(report.stage),
                          if (report.priority case final priority?) PriorityBadge(priority, compact: true),
                        ],
                      ),
                    ),
                    const SizedBox(width: 6),
                    Text(relativeTime(report.createdAt, DateTime.now()), style: const TextStyle(color: AppColors.textSecondary, fontSize: 12)),
                  ],
                ),
              ],
            ),
          ),
        ],
      ),
        ),
      ),
    );
  }
}

/// İhbarın ilk fotoğrafı; fotoğraf yoksa, yüklenirken ya da yüklenemezse kategori simgesi.
class _Thumb extends ConsumerWidget {
  const _Thumb({required this.path, required this.icon});

  final String? path;
  final IconData icon;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final placeholder = ColoredBox(color: AppColors.infoBg, child: Center(child: Icon(icon, color: AppColors.navy)));
    final bytes = path == null ? null : ref.watch(reportImageProvider(path!)).value;
    return ClipRRect(
      borderRadius: BorderRadius.circular(8),
      child: SizedBox(
        width: 64,
        height: 64,
        child: bytes == null
            ? placeholder
            : Image.memory(bytes, fit: BoxFit.cover, cacheWidth: 192, errorBuilder: (_, _, _) => placeholder),
      ),
    );
  }
}

/// "+N kişi daha bildirdi": aynı sorunu kullanıcıyla birlikte bildirenler. [count] kullanıcı dahil toplamdır.
class ReporterCount extends StatelessWidget {
  const ReporterCount(this.count, {super.key});

  final int count;

  @override
  Widget build(BuildContext context) {
    return Row(
      children: [
        const Icon(Icons.people_outline, size: 16, color: AppColors.navy),
        const SizedBox(width: 4),
        Text('+${count - 1} kişi daha bildirdi', style: const TextStyle(color: AppColors.navy, fontSize: 13, fontWeight: FontWeight.w600)),
      ],
    );
  }
}

class StatusBadge extends StatelessWidget {
  const StatusBadge(this.stage, {super.key});

  final ReportStage stage;

  @override
  Widget build(BuildContext context) {
    final (bg, fg) = switch (stage) {
      ReportStage.awaitingInfo => (AppColors.warning, Colors.white), // vatandaştan iş bekliyor: dolu ve vurgulu
      ReportStage.manualReview => (AppColors.neutralBg, AppColors.neutral),
      ReportStage.pending => (AppColors.warningBg, AppColors.warning),
      ReportStage.inProgress => (AppColors.infoBg, AppColors.info),
      ReportStage.resolved => (AppColors.successBg, AppColors.success),
    };
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
      decoration: BoxDecoration(color: bg, borderRadius: BorderRadius.circular(12)),
      child: Text(stage.label, style: TextStyle(fontSize: 12, fontWeight: FontWeight.w600, color: fg)),
    );
  }
}
