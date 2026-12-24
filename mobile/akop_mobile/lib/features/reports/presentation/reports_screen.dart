import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../../core/theme/app_colors.dart';
import '../application/report_providers.dart';
import '../domain/report.dart';
import 'report_card.dart';

class ReportsScreen extends ConsumerStatefulWidget {
  const ReportsScreen({super.key});

  @override
  ConsumerState<ReportsScreen> createState() => _ReportsScreenState();
}

class _ReportsScreenState extends ConsumerState<ReportsScreen> {
  /// Özet kutusuna dokununca yalnızca o durumdaki ihbarlar listelenir; null ise hepsi.
  ReportStatus? _filter;

  Future<void> _refresh() async {
    try {
      ref.invalidate(myReportsProvider);
      await ref.read(myReportsProvider.future);
    } catch (_) {
      if (mounted) {
        ScaffoldMessenger.of(context).showSnackBar(const SnackBar(content: Text('İhbarlar güncellenemedi. Bağlantınızı kontrol edin.')));
      }
    }
  }

  /// Detayda durum değişmiş olabilir (yanıt verildi, kurum üstlendi); dönünce liste de tazelenir.
  Future<void> _open(Report report) async {
    await context.push('/ihbar', extra: report);
    if (mounted) ref.invalidate(myReportsProvider);
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(title: const Text('İhbarlarım')),
      body: ref.watch(myReportsProvider).when(
        skipError: true, // yenileme başarısızsa eldeki liste kalır
        loading: () => const Center(child: CircularProgressIndicator()),
        error: (_, _) => _Message(
          icon: Icons.cloud_off_outlined,
          title: 'İhbarlar yüklenemedi',
          text: 'Bağlantınızı kontrol edip tekrar deneyin.',
          action: FilledButton(onPressed: () => ref.invalidate(myReportsProvider), child: const Text('Tekrar dene')),
        ),
        data: (list) => list.isEmpty ? const _FirstReport() : _list(list),
      ),
    );
  }

  Widget _list(List<Report> list) {
    final filter = _filter;
    final shown = filter == null ? list : list.where((r) => r.status == filter).toList();
    return RefreshIndicator(
      onRefresh: _refresh,
      child: ListView(
        padding: const EdgeInsets.fromLTRB(16, 16, 16, 96), // alttaki İhbar Et butonunun altında kalmasın
        children: [
          for (final r in list)
            if (r.stage == ReportStage.awaitingInfo)
              Padding(
                padding: const EdgeInsets.only(bottom: 12),
                child: _InfoNeeded(report: r, onTap: () => _open(r)),
              ),
          IntrinsicHeight(
            child: Row(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                for (final (i, s) in ReportStatus.values.indexed) ...[
                  if (i > 0) const SizedBox(width: 8),
                  Expanded(
                    child: _StatusTile(
                      status: s,
                      count: list.where((r) => r.status == s).length,
                      selected: s == filter,
                      onTap: () => setState(() => _filter = s == filter ? null : s),
                    ),
                  ),
                ],
              ],
            ),
          ),
          SizedBox(
            height: 56,
            child: Row(
              children: [
                Expanded(child: Text(filter?.label ?? 'Tüm ihbarlar', style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700))),
                if (filter != null) TextButton(onPressed: () => setState(() => _filter = null), child: const Text('Tümünü göster')),
              ],
            ),
          ),
          if (shown.isEmpty)
            const Padding(
              padding: EdgeInsets.symmetric(vertical: 32),
              child: Text('Bu durumda ihbarınız yok', textAlign: TextAlign.center, style: TextStyle(color: AppColors.textSecondary)),
            ),
          for (final r in shown)
            Padding(
              padding: const EdgeInsets.only(bottom: 12),
              child: ReportCard(report: r, onTap: () => _open(r)),
            ),
        ],
      ),
    );
  }
}

/// Kurumun yanıt beklediği ihbar; dokununca yanıtlanabildiği detay ekranı açılır.
class _InfoNeeded extends StatelessWidget {
  const _InfoNeeded({required this.report, required this.onTap});

  final Report report;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final request = report.openInfoRequest!;
    final shape = RoundedRectangleBorder(borderRadius: BorderRadius.circular(12), side: const BorderSide(color: AppColors.info));
    return Material(
      color: AppColors.infoBg,
      shape: shape,
      child: InkWell(
        customBorder: shape,
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.all(16),
          child: Row(
            children: [
              const Icon(Icons.mark_chat_unread_outlined, color: AppColors.info),
              const SizedBox(width: 12),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    const Text('Sizden bilgi bekleniyor', style: TextStyle(fontWeight: FontWeight.w700, color: AppColors.navy)),
                    const SizedBox(height: 4),
                    Text('${request.organizationName}: ${request.question}', maxLines: 2, overflow: TextOverflow.ellipsis),
                  ],
                ),
              ),
              const Icon(Icons.chevron_right, color: AppColors.info),
            ],
          ),
        ),
      ),
    );
  }
}

/// Bir durumdaki ihbar sayısı; dokununca listeyi o duruma süzer.
class _StatusTile extends StatelessWidget {
  const _StatusTile({required this.status, required this.count, required this.selected, required this.onTap});

  final ReportStatus status;
  final int count;
  final bool selected;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final (icon, color) = switch (status) {
      ReportStatus.pending => (Icons.schedule, AppColors.orange),
      ReportStatus.inProgress => (Icons.autorenew, AppColors.info),
      ReportStatus.resolved => (Icons.check_circle_outline, AppColors.success),
    };
    final shape = RoundedRectangleBorder(
      borderRadius: BorderRadius.circular(12),
      side: BorderSide(color: selected ? AppColors.navy : AppColors.border, width: selected ? 2 : 1),
    );
    return Semantics(
      button: true,
      selected: selected,
      child: Material(
        color: AppColors.surface,
        shape: shape,
        child: InkWell(
          customBorder: shape,
          onTap: onTap,
          child: Padding(
            padding: const EdgeInsets.symmetric(horizontal: 8, vertical: 12), // dar: büyük yazıda kelime bölünmesin
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Icon(icon, size: 20, color: color),
                const SizedBox(height: 8),
                Text('$count', style: const TextStyle(fontSize: 24, fontWeight: FontWeight.w700)),
                Text(status.label, style: const TextStyle(fontSize: 12, color: AppColors.textSecondary)),
              ],
            ),
          ),
        ),
      ),
    );
  }
}

/// Hiç ihbarı olmayan vatandaşa ihbarın nasıl yapıldığını anlatır.
class _FirstReport extends StatelessWidget {
  const _FirstReport();

  static const _steps = [
    (Icons.photo_camera_outlined, 'Sorunun fotoğrafını çekin'),
    (Icons.place_outlined, 'Haritada yerini seçin'),
    (Icons.send_outlined, 'Kısaca anlatıp gönderin'),
  ];

  @override
  Widget build(BuildContext context) {
    return Center(
      child: SingleChildScrollView(
        padding: const EdgeInsets.fromLTRB(24, 24, 24, 56),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            const Text('Henüz ihbarınız yok', textAlign: TextAlign.center, style: TextStyle(fontSize: 22, fontWeight: FontWeight.w700)),
            const SizedBox(height: 8),
            const Text(
              'Çevrenizde gördüğünüz bir sorunu üç adımda bildirin.',
              textAlign: TextAlign.center,
              style: TextStyle(color: AppColors.textSecondary),
            ),
            const SizedBox(height: 24),
            for (final (icon, text) in _steps)
              Container(
                margin: const EdgeInsets.only(bottom: 12),
                padding: const EdgeInsets.all(16),
                decoration: BoxDecoration(
                  color: AppColors.surface,
                  borderRadius: BorderRadius.circular(12),
                  border: Border.all(color: AppColors.border),
                ),
                child: Row(
                  children: [
                    Icon(icon, color: AppColors.info),
                    const SizedBox(width: 16),
                    Expanded(child: Text(text, style: const TextStyle(fontWeight: FontWeight.w600))),
                  ],
                ),
              ),
            const SizedBox(height: 12),
            FilledButton(onPressed: () => context.push('/yeni/foto'), child: const Text('İlk ihbarınızı oluşturun')),
          ],
        ),
      ),
    );
  }
}

class _Message extends StatelessWidget {
  const _Message({required this.icon, required this.title, required this.text, required this.action});

  final IconData icon;
  final String title;
  final String text;
  final Widget action;

  @override
  Widget build(BuildContext context) {
    return Center(
      child: Padding(
        padding: const EdgeInsets.all(32),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Icon(icon, size: 64, color: AppColors.textSecondary),
            const SizedBox(height: 16),
            Text(title, textAlign: TextAlign.center, style: const TextStyle(fontSize: 20, fontWeight: FontWeight.w600)),
            const SizedBox(height: 8),
            Text(text, textAlign: TextAlign.center, style: const TextStyle(color: AppColors.textSecondary)),
            const SizedBox(height: 16),
            action,
          ],
        ),
      ),
    );
  }
}
