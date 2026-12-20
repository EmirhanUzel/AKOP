import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../../core/theme/app_colors.dart';
import '../application/report_providers.dart';
import '../domain/report.dart';
import '../domain/report_category.dart';
import 'info_request.dart';
import 'report_card.dart';
import 'report_tracking.dart';

/// İhbar detayı: fotoğraflar (kaydırılır), durum, öncelik, süreç, açıklama ve konum.
/// Liste ekranındaki [Report] ile hemen açılır; güncel hâli arkadan API'den gelir, aşağı çekince yenilenir.
class ReportDetailScreen extends ConsumerWidget {
  const ReportDetailScreen({super.key, required Report report}) : _initial = report;

  final Report _initial;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    // Yenileme başarısızsa eldeki veri gösterilmeye devam eder
    final report = ref.watch(reportDetailProvider(_initial.id)).value ?? _initial;
    final priority = report.priority;
    final category = categoryOf(ref.watch(reportCategoriesProvider).value, report.categoryCode);
    final sub = category?.subcategories.where((s) => s.code == report.subcategoryCode).firstOrNull;
    return Scaffold(
      appBar: AppBar(
        centerTitle: true,
        leading: IconButton(icon: const Icon(Icons.arrow_back), tooltip: 'Geri', onPressed: () => context.pop()),
        title: const Text('İhbar detayı'),
      ),
      body: RefreshIndicator(
        onRefresh: () => ref
            .refresh(reportDetailProvider(_initial.id).future)
            .then<void>(
              (_) {},
              onError: (_) {
                if (context.mounted) {
                  ScaffoldMessenger.of(context).showSnackBar(const SnackBar(content: Text('İhbar güncellenemedi. Bağlantınızı kontrol edin.')));
                }
              },
            ),
        child: ListView(
          physics: const AlwaysScrollableScrollPhysics(),
          padding: const EdgeInsets.all(16),
          children: [
            if (report.imageUrls.isNotEmpty) ...[_PhotoPager(paths: report.imageUrls), const SizedBox(height: 16)],
            Text(
              report.title,
              style: Theme.of(context).textTheme.headlineSmall?.copyWith(color: AppColors.navy, fontWeight: FontWeight.w700),
            ),
            const SizedBox(height: 8),
            Row(
              children: [
                Expanded(child: Align(alignment: Alignment.centerLeft, child: StatusBadge(report.stage))),
                const SizedBox(width: 8),
                Text(relativeTime(report.createdAt, DateTime.now()), style: const TextStyle(color: AppColors.textSecondary, fontSize: 12)),
              ],
            ),
            if (report.reportCount > 1) ...[const SizedBox(height: 8), ReporterCount(report.reportCount)],
            if (report.duplicateOfReportId != null) ...[const SizedBox(height: 12), const _LinkedNote()],
            if (report.openInfoRequest case final info? when report.stage == ReportStage.awaitingInfo) ...[
              const SizedBox(height: 12),
              OpenInfoRequestCard(reportId: report.id, request: info),
            ],
            if (priority != null) ...[
              const SizedBox(height: 16),
              Row(children: [PriorityBadge(priority)]),
              if (priority.reasons.isNotEmpty) ...[
                const SizedBox(height: 8),
                const Text('Neden?', style: TextStyle(fontWeight: FontWeight.w600)),
                for (final reason in priority.reasons)
                  Padding(
                    padding: const EdgeInsets.only(top: 4),
                    child: Text('• $reason', style: const TextStyle(color: AppColors.textSecondary)),
                  ),
              ],
            ],
            const SizedBox(height: 16),
            const Text('Süreç', style: TextStyle(fontSize: 16, fontWeight: FontWeight.w600)),
            const SizedBox(height: 8),
            StatusTimeline(report),
            if (report.infoRequests.any((i) => !i.isOpen)) ...[
              const SizedBox(height: 16),
              const Text('Ek bilgi yanıtlarınız', style: TextStyle(fontSize: 16, fontWeight: FontWeight.w600)),
              for (final info in report.infoRequests.where((i) => !i.isOpen)) AnsweredInfoRequest(info),
            ],
            if (category != null) ...[
              const SizedBox(height: 12),
              Chip(
                avatar: Icon(category.icon, size: 16, color: AppColors.navy),
                label: Text(sub == null ? category.name : '${category.name} · ${sub.name}'),
                backgroundColor: AppColors.neutralBg,
                side: BorderSide.none,
                shape: const StadiumBorder(),
                labelStyle: const TextStyle(fontSize: 12, fontWeight: FontWeight.w600),
              ),
              for (final (q, a) in category.answerTexts(report.answers))
                Padding(
                  padding: const EdgeInsets.only(top: 4),
                  child: Text('$q $a', style: const TextStyle(color: AppColors.textSecondary)),
                ),
            ],
            if (report.description.isNotEmpty) ...[
              const SizedBox(height: 16),
              const Text('Açıklama', style: TextStyle(fontSize: 16, fontWeight: FontWeight.w600)),
              const SizedBox(height: 4),
              Text(report.description, style: const TextStyle(color: AppColors.textSecondary)),
            ],
            const SizedBox(height: 16),
            const Text('Konum', style: TextStyle(fontSize: 16, fontWeight: FontWeight.w600)),
            const SizedBox(height: 4),
            Row(
              children: [
                const Icon(Icons.place_outlined, size: 18, color: AppColors.textSecondary),
                const SizedBox(width: 6),
                Expanded(
                  child: Text(report.locationText, style: const TextStyle(color: AppColors.textSecondary)),
                ),
              ],
            ),
          ],
        ),
      ),
    );
  }
}

/// Bağlı (benzer) ihbar: vatandaşın ihbarı ayrı ilerlemez, ana ihbarın sürecini izler.
class _LinkedNote extends StatelessWidget {
  const _LinkedNote();

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.all(12),
      decoration: BoxDecoration(color: AppColors.infoBg, borderRadius: BorderRadius.circular(8)),
      child: const Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Icon(Icons.link, size: 18, color: AppColors.info),
          SizedBox(width: 8),
          Expanded(
            child: Text('Bu sorun daha önce bildirildi; süreç ana ihbar üzerinden ilerliyor.', style: TextStyle(color: AppColors.info)),
          ),
        ],
      ),
    );
  }
}

class _PhotoPager extends StatefulWidget {
  const _PhotoPager({required this.paths});

  final List<String> paths;

  @override
  State<_PhotoPager> createState() => _PhotoPagerState();
}

class _PhotoPagerState extends State<_PhotoPager> {
  int _page = 0;

  @override
  Widget build(BuildContext context) {
    return ClipRRect(
      borderRadius: BorderRadius.circular(12),
      child: SizedBox(
        height: 260,
        child: Stack(
          children: [
            PageView.builder(
              itemCount: widget.paths.length,
              onPageChanged: (i) => setState(() => _page = i),
              itemBuilder: (_, i) => _Photo(path: widget.paths[i]),
            ),
            if (widget.paths.length > 1)
              Positioned(
                right: 12,
                bottom: 12,
                child: Container(
                  padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
                  decoration: BoxDecoration(color: Colors.black54, borderRadius: BorderRadius.circular(12)),
                  child: Text(
                    '${_page + 1} / ${widget.paths.length}',
                    style: const TextStyle(color: Colors.white, fontSize: 12, fontWeight: FontWeight.w600),
                  ),
                ),
              ),
          ],
        ),
      ),
    );
  }
}

class _Photo extends ConsumerWidget {
  const _Photo({required this.path});

  final String path;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    const failed = ColoredBox(
      color: AppColors.neutralBg,
      child: Center(
        child: Text('Fotoğraf yüklenemedi', style: TextStyle(color: AppColors.textSecondary)),
      ),
    );
    return ref
        .watch(reportImageProvider(path))
        .when(
          loading: () => const ColoredBox(
            color: AppColors.neutralBg,
            child: Center(child: CircularProgressIndicator(color: AppColors.navy)),
          ),
          error: (_, _) => failed,
          data: (bytes) => Image.memory(bytes, fit: BoxFit.cover, width: double.infinity, errorBuilder: (_, _, _) => failed),
        );
  }
}
