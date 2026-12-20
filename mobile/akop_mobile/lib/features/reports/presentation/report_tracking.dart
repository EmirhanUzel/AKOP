import 'package:flutter/material.dart';

import '../../../core/theme/app_colors.dart';
import '../domain/report.dart';

/// Kartta tek satırlık bilgi: önce vatandaştan beklenen iş, yoksa kurum durumu. Gösterilecek bir şey yoksa null.
String? trackingSummary(Report report) {
  if (report.stage == ReportStage.awaitingInfo) return '${report.openInfoRequest!.organizationName} sizden ek bilgi istiyor';
  final routing = report.routing;
  return routing == null ? null : routingSummary(routing);
}

/// Tek satırlık kurum bilgisi ("Çankaya Belediyesi değerlendiriyor").
String routingSummary(ReportRouting routing) {
  switch (routing.state) {
    case RoutingState.unrouted:
      return 'Uygun kurum aranıyor';
    case RoutingState.rejected:
      return 'Kurumlar uygun bulmadı, manuel incelemede';
    case RoutingState.accepted:
      return routing.acceptedBy == null ? 'Bir kurum üstlendi' : '${routing.acceptedBy} üstlendi';
    case RoutingState.proposed:
      final names = routing.organizations.where((o) => o.isProposed).map((o) => o.name).toList();
      if (names.isEmpty) return 'Kurum değerlendiriyor';
      return names.length == 1 ? '${names.first} değerlendiriyor' : '${names.first} ve ${names.length - 1} kurum daha değerlendiriyor';
  }
}

/// Öncelik rozeti. Acil ve Yüksek dolu ve simgeli (vurgulu), Orta ve Düşük sade.
class PriorityBadge extends StatelessWidget {
  const PriorityBadge(this.priority, {super.key, this.compact = false});

  final ReportPriority priority;

  /// Kart için küçük çip.
  final bool compact;

  @override
  Widget build(BuildContext context) {
    final (bg, fg) = switch (priority.level) {
      PriorityLevel.critical => (AppColors.danger, Colors.white),
      PriorityLevel.high => (AppColors.warningBg, AppColors.warning),
      PriorityLevel.medium => (AppColors.infoBg, AppColors.info),
      PriorityLevel.low => (AppColors.neutralBg, AppColors.neutral),
    };
    final strong = priority.level == PriorityLevel.critical || priority.level == PriorityLevel.high;
    return Semantics(
      label: 'Öncelik: ${priority.label}',
      excludeSemantics: true,
      child: Container(
        padding: EdgeInsets.symmetric(horizontal: compact ? 8 : 10, vertical: compact ? 2 : 4),
        decoration: BoxDecoration(
          color: bg,
          borderRadius: BorderRadius.circular(12),
          border: priority.level == PriorityLevel.high ? Border.all(color: AppColors.warning) : null,
        ),
        child: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            if (strong) ...[Icon(Icons.priority_high, size: compact ? 12 : 14, color: fg), const SizedBox(width: 2)],
            Text(
              compact ? priority.label : 'Öncelik: ${priority.label}',
              style: TextStyle(fontSize: compact ? 11 : 12, fontWeight: strong ? FontWeight.w700 : FontWeight.w600, color: fg),
            ),
          ],
        ),
      ),
    );
  }
}

enum _Step { done, current, problem, action, waiting }

/// Süreç zaman çizelgesi: alındı → önceliklendirildi → kuruma yönlendirildi → kurum değerlendirmesi → çözüldü.
/// Kurum ek bilgi istediyse değerlendirmeden önce bir "Ek bilgi" adımı daha görünür.
class StatusTimeline extends StatelessWidget {
  const StatusTimeline(this.report, {super.key});

  final Report report;

  @override
  Widget build(BuildContext context) {
    final r = report;
    final resolved = r.status == ReportStatus.resolved;
    final routing = r.routing;
    final state = routing?.state;
    final orgs = routing?.organizations ?? const <RoutedOrganization>[];
    final shownOrgs = state == RoutingState.accepted ? orgs.where((o) => o.name == routing!.acceptedBy).toList() : orgs;
    final orgLines = (shownOrgs.isEmpty ? orgs : shownOrgs)
        .map((o) => '${o.name}${o.departmentName == null ? '' : ' · ${o.departmentName}'}${o.isRejected ? ' (uygun bulmadı)' : ''}')
        .join('\n');

    // Çözülen ihbarda önceki adımların hepsi tamamlanmış sayılır
    _Step after(_Step s) => resolved ? _Step.done : s;

    final steps = <(String, String?, _Step)>[
      ('İhbar alındı', _date(r.createdAt), _Step.done),
      ('Önceliklendirildi', r.priority?.label, after(r.priority == null ? _Step.current : _Step.done)),
      switch (state) {
        RoutingState.unrouted => ('Uygun kurum aranıyor', 'Manuel incelemede', after(_Step.current)),
        null => ('Kuruma yönlendirilecek', null, after(_Step.waiting)),
        _ => ('Kuruma yönlendirildi', orgLines.isEmpty ? null : orgLines, _Step.done),
      },
      if (r.infoRequests.lastOrNull case final info?)
        info.isOpen
            ? ('Ek bilgi istendi', '${info.organizationName} yanıtınızı bekliyor', after(_Step.action))
            : ('Ek bilgi yanıtlandı', _date(info.answeredAt!), _Step.done),
      switch (state) {
        RoutingState.proposed => ('Kurum değerlendirmesi', 'Değerlendiriliyor', after(_Step.current)),
        RoutingState.accepted => ('Kurum değerlendirmesi', routingSummary(routing!), _Step.done),
        RoutingState.rejected => ('Kurum değerlendirmesi', routingSummary(routing!), after(_Step.problem)),
        _ => ('Kurum değerlendirmesi', null, after(_Step.waiting)),
      },
      ('Çözüldü', null, resolved ? _Step.done : _Step.waiting),
    ];

    return Column(
      children: [
        for (final (i, (title, subtitle, step)) in steps.indexed)
          _TimelineRow(title: title, subtitle: subtitle, step: step, last: i == steps.length - 1),
      ],
    );
  }

  static String _date(DateTime d) {
    String two(int n) => n.toString().padLeft(2, '0');
    return '${two(d.day)}.${two(d.month)}.${d.year} ${two(d.hour)}:${two(d.minute)}';
  }
}

class _TimelineRow extends StatelessWidget {
  const _TimelineRow({required this.title, required this.subtitle, required this.step, required this.last});

  final String title;
  final String? subtitle;
  final _Step step;
  final bool last;

  @override
  Widget build(BuildContext context) {
    final (icon, color) = switch (step) {
      _Step.done => (Icons.check_circle, AppColors.success),
      _Step.current => (Icons.radio_button_checked, AppColors.info),
      _Step.problem => (Icons.error, AppColors.warning),
      _Step.action => (Icons.help, AppColors.warning),
      _Step.waiting => (Icons.radio_button_unchecked, AppColors.border),
    };
    final stateText = switch (step) {
      _Step.done => 'tamamlandı',
      _Step.current => 'sürüyor',
      _Step.problem => 'inceleniyor',
      _Step.action => 'yanıtınız bekleniyor',
      _Step.waiting => 'bekliyor',
    };
    return Semantics(
      label: '$title, $stateText${subtitle == null ? '' : ', $subtitle'}',
      excludeSemantics: true,
      child: IntrinsicHeight(
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Column(
              children: [
                Icon(icon, size: 22, color: color),
                if (!last) Expanded(child: Container(width: 2, color: step == _Step.done ? AppColors.success : AppColors.border)),
              ],
            ),
            const SizedBox(width: 12),
            Expanded(
              child: Padding(
                padding: EdgeInsets.only(bottom: last ? 0 : 16),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      title,
                      style: TextStyle(
                        fontWeight: FontWeight.w600,
                        color: step == _Step.waiting ? AppColors.textSecondary : AppColors.text,
                      ),
                    ),
                    if (subtitle != null) ...[
                      const SizedBox(height: 2),
                      Text(subtitle!, style: const TextStyle(color: AppColors.textSecondary, fontSize: 13)),
                    ],
                  ],
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}
