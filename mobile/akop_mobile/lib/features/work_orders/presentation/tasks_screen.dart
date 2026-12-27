import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../../core/theme/app_colors.dart';
import '../application/work_order_providers.dart';
import '../domain/work_order.dart';

/// "28.12.2026 09:30"
String formatDate(DateTime d) {
  String two(int n) => n.toString().padLeft(2, '0');
  return '${two(d.day)}.${two(d.month)}.${d.year} ${two(d.hour)}:${two(d.minute)}';
}

/// Saha personelinin ana ekranı: açık işler bitiş zamanına göre, altında kapananlar.
class TasksScreen extends ConsumerWidget {
  const TasksScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    return Scaffold(
      appBar: AppBar(title: const Text('Görevler')),
      body: ref.watch(myWorkOrdersProvider).when(
            skipError: true, // yenileme başarısızsa eldeki liste kalır
            loading: () => const Center(child: CircularProgressIndicator()),
            error: (_, _) => _Message(
              icon: Icons.cloud_off_outlined,
              title: 'Görevler yüklenemedi',
              text: 'Bağlantınızı kontrol edip tekrar deneyin.',
              action: FilledButton(onPressed: () => ref.invalidate(myWorkOrdersProvider), child: const Text('Tekrar dene')),
            ),
            data: (list) => RefreshIndicator(
              onRefresh: () => ref.refresh(myWorkOrdersProvider.future).then<void>((_) {}, onError: (_) {
                if (context.mounted) {
                  ScaffoldMessenger.of(context).showSnackBar(const SnackBar(content: Text('Görevler güncellenemedi. Bağlantınızı kontrol edin.')));
                }
              }),
              child: list.isEmpty
                  ? const _Empty()
                  : ListView(padding: const EdgeInsets.all(16), children: [
                      ..._section(context, ref, 'Açık işler', list.where((o) => !o.status.isClosed).toList()..sort(_byDue)),
                      ..._section(context, ref, 'Kapananlar', list.where((o) => o.status.isClosed).toList()),
                    ]),
            ),
          ),
    );
  }

  /// Bitiş zamanı yakın olan önce, zamanı olmayan sonda.
  static int _byDue(WorkOrder a, WorkOrder b) {
    if (a.dueAt == null || b.dueAt == null) return a.dueAt == b.dueAt ? 0 : (a.dueAt == null ? 1 : -1);
    return a.dueAt!.compareTo(b.dueAt!);
  }

  List<Widget> _section(BuildContext context, WidgetRef ref, String title, List<WorkOrder> orders) => [
        if (orders.isNotEmpty)
          Padding(
            padding: const EdgeInsets.only(top: 4, bottom: 12),
            child: Text('$title (${orders.length})', style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w700)),
          ),
        for (final o in orders)
          Padding(
            padding: const EdgeInsets.only(bottom: 12),
            child: _TaskCard(
              order: o,
              onTap: () async {
                await context.push('/gorev', extra: o);
                if (context.mounted) ref.invalidate(myWorkOrdersProvider);
              },
            ),
          ),
      ];
}

class _TaskCard extends StatelessWidget {
  const _TaskCard({required this.order, required this.onTap});

  final WorkOrder order;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final shape = RoundedRectangleBorder(borderRadius: BorderRadius.circular(12), side: const BorderSide(color: AppColors.border));
    return Material(
      color: AppColors.surface,
      shape: shape,
      child: InkWell(
        customBorder: shape,
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.all(16),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(order.title, style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w600)),
              if (order.description case final text?) ...[
                const SizedBox(height: 4),
                Text(text, maxLines: 2, overflow: TextOverflow.ellipsis, style: const TextStyle(color: AppColors.textSecondary, fontSize: 13)),
              ],
              const SizedBox(height: 12),
              Wrap(
                spacing: 8,
                runSpacing: 8,
                crossAxisAlignment: WrapCrossAlignment.center,
                children: [
                  TaskStatusBadge(order.status),
                  if (order.dueAt case final due? when !order.status.isClosed) DueText(due, overdue: order.isOverdue),
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class DueText extends StatelessWidget {
  const DueText(this.due, {super.key, required this.overdue});

  final DateTime due;
  final bool overdue;

  @override
  Widget build(BuildContext context) {
    final color = overdue ? AppColors.danger : AppColors.textSecondary;
    return Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        Icon(overdue ? Icons.error_outline : Icons.schedule, size: 16, color: color),
        const SizedBox(width: 4),
        Flexible(
          child: Text(
            '${overdue ? 'Gecikti' : 'Bitiş'}: ${formatDate(due)}',
            style: TextStyle(color: color, fontSize: 13, fontWeight: overdue ? FontWeight.w600 : null),
          ),
        ),
      ],
    );
  }
}

class TaskStatusBadge extends StatelessWidget {
  const TaskStatusBadge(this.status, {super.key});

  final WorkOrderStatus status;

  @override
  Widget build(BuildContext context) {
    final (bg, fg) = switch (status) {
      WorkOrderStatus.created || WorkOrderStatus.cancelled => (AppColors.neutralBg, AppColors.neutral),
      WorkOrderStatus.assigned || WorkOrderStatus.onHold => (AppColors.warningBg, AppColors.warning),
      WorkOrderStatus.inProgress => (AppColors.infoBg, AppColors.info),
      WorkOrderStatus.completed => (AppColors.successBg, AppColors.success),
    };
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 4),
      decoration: BoxDecoration(color: bg, borderRadius: BorderRadius.circular(12)),
      child: Text(status.label, style: TextStyle(fontSize: 12, fontWeight: FontWeight.w600, color: fg)),
    );
  }
}

/// Aşağı çekince yenilensin diye boş ekran da kaydırılabilir.
class _Empty extends StatelessWidget {
  const _Empty();

  @override
  Widget build(BuildContext context) => LayoutBuilder(
        builder: (_, box) => SingleChildScrollView(
          physics: const AlwaysScrollableScrollPhysics(),
          child: SizedBox(
            height: box.maxHeight,
            child: const _Message(
              icon: Icons.engineering_outlined,
              title: 'Henüz görev atanmadı',
              text: 'Size atanan işler burada görünecek.',
            ),
          ),
        ),
      );
}

class _Message extends StatelessWidget {
  const _Message({required this.icon, required this.title, required this.text, this.action});

  final IconData icon;
  final String title;
  final String text;
  final Widget? action;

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
            if (action case final button?) ...[const SizedBox(height: 16), button],
          ],
        ),
      ),
    );
  }
}
