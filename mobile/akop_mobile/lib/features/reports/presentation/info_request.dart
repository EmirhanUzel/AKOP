import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../core/theme/app_colors.dart';
import '../../../core/widgets/form_fields.dart';
import '../application/report_providers.dart';
import '../data/report_repository.dart';
import '../domain/report.dart';
import 'new_report/photo_widgets.dart';

// Sunucudaki InfoRequestLimits ile aynı
const _answerMinLength = 2;
const _answerMaxLength = 1000;
const _maxAnswerPhotos = 3;

/// Yanıt bekleyen ek bilgi talebi: kurumun sorusu ve "Yanıtla" düğmesi.
class OpenInfoRequestCard extends ConsumerWidget {
  const OpenInfoRequestCard({super.key, required this.reportId, required this.request});

  final String reportId;
  final InfoRequest request;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    Future<void> answer() async {
      final sent = await showModalBottomSheet<bool>(
        context: context,
        isScrollControlled: true,
        useSafeArea: true,
        enableDrag: false, // gönderim sürerken sürükleyerek kapanmasın
        backgroundColor: AppColors.surface,
        builder: (_) => _AnswerSheet(reportId: reportId, request: request),
      );
      if (!context.mounted) return;
      if (sent == true) {
        ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text('Yanıtınız ${request.organizationName} kurumuna iletildi.')));
      }
      ref.invalidate(reportDetailProvider(reportId));
    }

    return Container(
      padding: const EdgeInsets.all(16),
      decoration: BoxDecoration(
        color: AppColors.warningBg,
        borderRadius: BorderRadius.circular(12),
        border: Border.all(color: AppColors.warning),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Row(
            children: [
              const Icon(Icons.help_outline, size: 20, color: AppColors.warning),
              const SizedBox(width: 8),
              Expanded(
                child: Text(
                  '${request.organizationName} ek bilgi istiyor',
                  style: const TextStyle(color: AppColors.warning, fontWeight: FontWeight.w700),
                ),
              ),
            ],
          ),
          const SizedBox(height: 8),
          Text(request.question),
          const SizedBox(height: 12),
          FilledButton(onPressed: answer, child: const Text('Yanıtla')),
        ],
      ),
    );
  }
}

/// Yanıtlanmış ek bilgi talebi: soru, yanıt ve yanıt fotoğrafları.
class AnsweredInfoRequest extends ConsumerWidget {
  const AnsweredInfoRequest(this.request, {super.key});

  final InfoRequest request;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    return Container(
      width: double.infinity,
      margin: const EdgeInsets.only(top: 8),
      padding: const EdgeInsets.all(12),
      decoration: BoxDecoration(color: AppColors.surface, borderRadius: BorderRadius.circular(8), border: Border.all(color: AppColors.border)),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text('${request.organizationName}: ${request.question}', style: const TextStyle(color: AppColors.textSecondary, fontSize: 13)),
          const SizedBox(height: 6),
          Text(request.answer ?? ''),
          if (request.answerImageUrls.isNotEmpty) ...[
            const SizedBox(height: 8),
            Wrap(
              spacing: 8,
              runSpacing: 8,
              children: [
                for (final (i, path) in request.answerImageUrls.indexed)
                  ClipRRect(
                    borderRadius: BorderRadius.circular(8),
                    child: SizedBox.square(
                      dimension: 72,
                      child: switch (ref.watch(reportImageProvider(path)).value) {
                        final bytes? => Image.memory(
                            bytes,
                            fit: BoxFit.cover,
                            cacheWidth: 216,
                            semanticLabel: 'Yanıt fotoğrafı ${i + 1}',
                            errorBuilder: (_, _, _) => const _PhotoPlaceholder(),
                          ),
                        null => const _PhotoPlaceholder(),
                      },
                    ),
                  ),
              ],
            ),
          ],
        ],
      ),
    );
  }
}

class _PhotoPlaceholder extends StatelessWidget {
  const _PhotoPlaceholder();

  @override
  Widget build(BuildContext context) =>
      const ColoredBox(color: AppColors.neutralBg, child: Icon(Icons.image_outlined, color: AppColors.textSecondary));
}

/// Yanıt formu: metin ve isteğe bağlı en çok 3 fotoğraf. Gönderilirse true ile kapanır.
class _AnswerSheet extends ConsumerStatefulWidget {
  const _AnswerSheet({required this.reportId, required this.request});

  final String reportId;
  final InfoRequest request;

  @override
  ConsumerState<_AnswerSheet> createState() => _AnswerSheetState();
}

class _AnswerSheetState extends ConsumerState<_AnswerSheet> {
  final _answer = TextEditingController();
  final _photos = <String>[];
  bool _sending = false;
  String? _error;

  @override
  void dispose() {
    _answer.dispose();
    super.dispose();
  }

  Future<void> _addFromCamera() async {
    final photo = await pickFromCamera();
    if (photo != null && mounted) setState(() => _photos.add(photo));
  }

  Future<void> _addFromGallery() async {
    final photos = await pickFromGallery(_maxAnswerPhotos - _photos.length);
    if (mounted) setState(() => _photos.addAll(photos));
  }

  Future<void> _send() async {
    setState(() {
      _sending = true;
      _error = null;
    });
    try {
      await ref.read(reportRepositoryProvider).answerInfoRequest(widget.reportId, widget.request.id, _answer.text.trim(), _photos);
      if (mounted) Navigator.of(context).pop(true);
    } catch (e) {
      if (!mounted) return;
      setState(() {
        _sending = false;
        _error = e is ReportRejected ? e.message : 'Yanıt gönderilemedi. Bağlantınızı kontrol edip tekrar deneyin.';
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final canAdd = !_sending && _photos.length < _maxAnswerPhotos;
    return PopScope(
      canPop: !_sending,
      child: SingleChildScrollView(
        padding: EdgeInsets.fromLTRB(16, 16, 16, 16 + MediaQuery.viewInsetsOf(context).bottom),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                const Expanded(child: Text('Ek bilgi gönder', style: TextStyle(fontSize: 18, fontWeight: FontWeight.w700, color: AppColors.navy))),
                IconButton(tooltip: 'Kapat', onPressed: _sending ? null : () => Navigator.of(context).pop(), icon: const Icon(Icons.close)),
              ],
            ),
            Text(widget.request.question, style: const TextStyle(color: AppColors.textSecondary)),
            const SizedBox(height: 16),
            const FieldLabel('Yanıtınız', required: true),
            TextField(
              controller: _answer,
              enabled: !_sending,
              minLines: 3,
              maxLines: 6,
              maxLength: _answerMaxLength,
              textCapitalization: TextCapitalization.sentences,
              decoration: const InputDecoration(hintText: 'Kurumun sorusunu yanıtlayın…'),
            ),
            const SizedBox(height: 8),
            const FieldLabel('Fotoğraf', optional: true),
            if (_photos.isNotEmpty)
              PhotoStrip(photos: _photos, onRemove: (i) => _sending ? null : setState(() => _photos.removeAt(i)))
            else
              const Text('En fazla $_maxAnswerPhotos fotoğraf ekleyebilirsiniz.', style: TextStyle(fontSize: 12, color: AppColors.textSecondary)),
            Row(
              children: [
                TextButton.icon(onPressed: canAdd ? _addFromCamera : null, icon: const Icon(Icons.photo_camera_outlined), label: const Text('Çek')),
                TextButton.icon(onPressed: canAdd ? _addFromGallery : null, icon: const Icon(Icons.image_outlined), label: const Text('Galeriden seç')),
              ],
            ),
            if (_error case final error?)
              Padding(
                padding: const EdgeInsets.symmetric(vertical: 8),
                child: Semantics(liveRegion: true, child: Text(error, style: const TextStyle(color: AppColors.danger))),
              ),
            const SizedBox(height: 8),
            ListenableBuilder(
              listenable: _answer,
              builder: (_, _) => FilledButton(
                onPressed: _sending || _answer.text.trim().length < _answerMinLength ? null : _send,
                child: Text(_sending ? 'Gönderiliyor…' : 'Yanıtı gönder'),
              ),
            ),
          ],
        ),
      ),
    );
  }
}
