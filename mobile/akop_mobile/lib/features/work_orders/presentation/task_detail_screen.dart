import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../../core/theme/app_colors.dart';
import '../../reports/application/report_providers.dart';
import '../../reports/presentation/report_map.dart';
import '../application/work_order_providers.dart';
import '../data/work_order_repository.dart';
import '../domain/work_order.dart';
import 'tasks_screen.dart';

/// Görev detayı: iş yeri, işlem geçmişi ve durum düğmeleri.
/// Listedeki [WorkOrder] ile hemen açılır; güncel hâli arkadan gelir.
class TaskDetailScreen extends ConsumerStatefulWidget {
  const TaskDetailScreen({super.key, required this.initial});

  final WorkOrder initial;

  @override
  ConsumerState<TaskDetailScreen> createState() => _TaskDetailScreenState();
}

class _TaskDetailScreenState extends ConsumerState<TaskDetailScreen> {
  bool _busy = false;

  String get _id => widget.initial.id;

  void _show(String text) => ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(text)));

  /// İşlemi yapar ve görevi yeniler. Sunucu reddederse de yenilenir: durum başka yerden değişmiş olabilir.
  Future<void> _run(Future<void> Function(WorkOrderRepository repo) action, String done) async {
    setState(() => _busy = true);
    var message = done;
    try {
      await action(ref.read(workOrderRepositoryProvider));
    } on WorkOrderRejected catch (e) {
      message = e.message;
    } catch (_) {
      message = 'İşlem yapılamadı. Bağlantınızı kontrol edin.';
    }
    if (!mounted) return;
    ref.invalidate(workOrderDetailProvider(_id));
    await ref.read(workOrderDetailProvider(_id).future).then<void>((_) {}, onError: (_) {});
    if (!mounted) return;
    setState(() => _busy = false);
    _show(message);
  }

  Future<void> _move(WorkOrderStatus status, {String? note}) =>
      _run((repo) => repo.changeStatus(_id, status, note: note), 'Görev durumu: ${status.label}');

  Future<void> _write({required String title, required String button, required bool required, String? info, required Future<void> Function(String? note) onSave}) async {
    final note = await showModalBottomSheet<String>(
      context: context,
      isScrollControlled: true,
      builder: (_) => _NoteSheet(title: title, button: button, required: required, info: info),
    );
    if (note != null) await onSave(note.isEmpty ? null : note);
  }

  @override
  Widget build(BuildContext context) {
    final order = ref.watch(workOrderDetailProvider(_id)).value ?? widget.initial;
    final place = ref.watch(workPlaceProvider(order.reportId));
    return Scaffold(
      appBar: AppBar(
        centerTitle: true,
        leading: IconButton(icon: const Icon(Icons.arrow_back), tooltip: 'Geri', onPressed: () => context.pop()),
        title: const Text('Görev detayı'),
      ),
      bottomNavigationBar: _actions(order),
      body: RefreshIndicator(
        onRefresh: () => ref
            .refresh(workOrderDetailProvider(_id).future)
            .then<void>((_) {}, onError: (_) => mounted ? _show('Görev güncellenemedi. Bağlantınızı kontrol edin.') : null),
        child: ListView(
          physics: const AlwaysScrollableScrollPhysics(),
          padding: const EdgeInsets.all(16),
          children: [
            Text(order.title, style: Theme.of(context).textTheme.headlineSmall?.copyWith(color: AppColors.navy, fontWeight: FontWeight.w700)),
            const SizedBox(height: 8),
            Wrap(
              spacing: 8,
              runSpacing: 8,
              crossAxisAlignment: WrapCrossAlignment.center,
              children: [
                TaskStatusBadge(order.status),
                if (order.dueAt case final due? when !order.status.isClosed) DueText(due, overdue: order.isOverdue),
              ],
            ),
            if (order.description case final text?) ...[const _Heading('Yapılacak iş'), Text(text)],
            const _Heading('Konum'),
            place.when(
              loading: () => const LinearProgressIndicator(),
              error: (_, _) => const Text('Konum yüklenemedi.', style: TextStyle(color: AppColors.textSecondary)),
              data: (p) => p == null
                  ? const Text('Bu ihbarın konumu görüntülenemiyor.', style: TextStyle(color: AppColors.textSecondary))
                  : _Place(p),
            ),
            if (order.events.isNotEmpty) const _Heading('İşlem geçmişi'),
            for (final (i, e) in order.events.indexed) _EventRow(e, last: i == order.events.length - 1),
          ],
        ),
      ),
    );
  }

  /// Düğmeler sunucunun izin verdiği geçişlerden üretilir; kapanan görevde hiçbiri yoktur.
  Widget? _actions(WorkOrder order) {
    if (order.status.isClosed) return null;
    final main = order.canMoveTo(WorkOrderStatus.completed)
        ? FilledButton.icon(
            icon: const Icon(Icons.check),
            label: const Text('Tamamla'),
            onPressed: _busy
                ? null
                : () => _write(
                      title: 'Görev tamamlansın mı?',
                      info: 'İhbar da çözüldü olarak işaretlenir ve vatandaş bunu görür.',
                      button: 'Tamamla',
                      required: false,
                      onSave: (note) => _move(WorkOrderStatus.completed, note: note),
                    ),
          )
        : order.canMoveTo(WorkOrderStatus.inProgress)
            ? FilledButton.icon(
                icon: const Icon(Icons.play_arrow),
                label: Text(order.status == WorkOrderStatus.onHold ? 'Devam et' : 'İşe başla'),
                onPressed: _busy ? null : () => _move(WorkOrderStatus.inProgress),
              )
            : null;
    return DecoratedBox(
      decoration: const BoxDecoration(color: AppColors.surface, border: Border(top: BorderSide(color: AppColors.border))),
      child: SafeArea(
        top: false,
        child: Padding(
          padding: const EdgeInsets.all(16),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              if (main != null) ...[main, const SizedBox(height: 8)],
              Row(
                children: [
                  if (order.canMoveTo(WorkOrderStatus.onHold)) ...[
                    Expanded(
                      child: OutlinedButton(
                        onPressed: _busy
                            ? null
                            : () => _write(
                                  title: 'Neden bekletiliyor?',
                                  button: 'Beklet',
                                  required: true,
                                  onSave: (note) => _move(WorkOrderStatus.onHold, note: note),
                                ),
                        child: const Text('Beklet'),
                      ),
                    ),
                    const SizedBox(width: 8),
                  ],
                  Expanded(
                    child: OutlinedButton(
                      onPressed: _busy
                          ? null
                          : () => _write(
                                title: 'Not ekle',
                                button: 'Kaydet',
                                required: true,
                                onSave: (note) => _run((repo) => repo.addNote(_id, note!), 'Not eklendi'),
                              ),
                      child: const Text('Not ekle'),
                    ),
                  ),
                ],
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _Heading extends StatelessWidget {
  const _Heading(this.text);

  final String text;

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.only(top: 24, bottom: 8),
        child: Text(text, style: const TextStyle(fontSize: 16, fontWeight: FontWeight.w600)),
      );
}

class _Place extends ConsumerWidget {
  const _Place(this.place);

  final WorkPlace place;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final photo = place.imageUrls.isEmpty ? null : ref.watch(reportImageProvider(place.imageUrls.first)).value;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        StaticReportMap(center: place.location),
        const SizedBox(height: 8),
        Row(
          children: [
            const Icon(Icons.place_outlined, size: 18, color: AppColors.textSecondary),
            const SizedBox(width: 6),
            Expanded(child: Text(place.address, style: const TextStyle(color: AppColors.textSecondary))),
          ],
        ),
        if (place.description.isNotEmpty || photo != null) const _Heading('Vatandaşın bildirimi'),
        if (place.description.isNotEmpty) Text(place.description, style: const TextStyle(color: AppColors.textSecondary)),
        if (photo != null) ...[
          const SizedBox(height: 8),
          ClipRRect(
            borderRadius: BorderRadius.circular(12),
            child: Image.memory(photo, height: 200, width: double.infinity, fit: BoxFit.cover, errorBuilder: (_, _, _) => const SizedBox.shrink()),
          ),
        ],
      ],
    );
  }
}

class _EventRow extends StatelessWidget {
  const _EventRow(this.event, {required this.last});

  final WorkOrderEvent event;
  final bool last;

  @override
  Widget build(BuildContext context) {
    return IntrinsicHeight(
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Column(
            children: [
              const Icon(Icons.circle, size: 12, color: AppColors.info),
              if (!last) Expanded(child: Container(width: 2, color: AppColors.border)),
            ],
          ),
          const SizedBox(width: 12),
          Expanded(
            child: Padding(
              padding: EdgeInsets.only(bottom: last ? 0 : 16),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(event.title, style: const TextStyle(fontWeight: FontWeight.w600)),
                  Text(formatDate(event.createdAt), style: const TextStyle(color: AppColors.textSecondary, fontSize: 12)),
                  if (event.note case final note?) Text(note, style: const TextStyle(fontSize: 13)),
                ],
              ),
            ),
          ),
        ],
      ),
    );
  }
}

/// Metin sorar; kaydedilince metni, vazgeçilince null döner. [required] değilse boş metinle de kaydedilir.
class _NoteSheet extends StatefulWidget {
  const _NoteSheet({required this.title, required this.button, required this.required, this.info});

  final String title;
  final String button;
  final bool required;
  final String? info;

  @override
  State<_NoteSheet> createState() => _NoteSheetState();
}

class _NoteSheetState extends State<_NoteSheet> {
  final _text = TextEditingController();

  @override
  void dispose() {
    _text.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: EdgeInsets.fromLTRB(16, 24, 16, 16 + MediaQuery.viewInsetsOf(context).bottom + MediaQuery.viewPaddingOf(context).bottom),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(widget.title, style: const TextStyle(fontSize: 18, fontWeight: FontWeight.w700)),
          if (widget.info case final info?) ...[const SizedBox(height: 4), Text(info, style: const TextStyle(color: AppColors.textSecondary))],
          const SizedBox(height: 12),
          TextField(
            controller: _text,
            autofocus: widget.required,
            maxLength: 1000,
            minLines: 2,
            maxLines: 5,
            decoration: InputDecoration(labelText: widget.required ? 'Açıklama' : 'Not (isteğe bağlı)'),
          ),
          const SizedBox(height: 8),
          ValueListenableBuilder(
            valueListenable: _text,
            builder: (context, value, _) => FilledButton(
              onPressed: widget.required && value.text.trim().isEmpty ? null : () => Navigator.pop(context, value.text.trim()),
              child: Text(widget.button),
            ),
          ),
          TextButton(onPressed: () => Navigator.pop(context), child: const Text('Vazgeç')),
        ],
      ),
    );
  }
}
