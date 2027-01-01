import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/format.dart';
import '../../core/theme.dart';
import '../../data/models.dart';
import '../../state/data_providers.dart';
import '../../state/live_controller.dart';
import '../widgets/states.dart';
import '../widgets/task_row.dart';
import '../widgets/timeline_strip.dart';

/// Tek bakışta: beni bekleyen bir şey var mı, son saatler nasıl geçti?
class DashboardScreen extends ConsumerWidget {
  const DashboardScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) => AsyncBody(
    value: ref.watch(dashboardProvider),
    onRetry: () => ref.invalidate(dashboardProvider),
    builder: (loaded) =>
        RefreshIndicator(onRefresh: () => ref.refresh(dashboardProvider.future), child: _DashboardBody(loaded)),
  );
}

/// Ekranın tepesindeki cümle. Sıra önemlidir: önce kullanıcıdan beklenen iş.
(String, Color) dashboardHeadline(DashboardStats stats) {
  if (stats.waitingCount > 0) {
    return ('${stats.waitingCount} görev seni bekliyor', AtnColors.waiting);
  }
  if (stats.activeCount > 0) {
    return ('${stats.activeCount} görev sürüyor', AtnColors.text);
  }
  return ('Süren görev yok', AtnColors.text);
}

class _DashboardBody extends ConsumerWidget {
  const _DashboardBody(this.loaded);

  final Loaded<DashboardStats> loaded;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final text = Theme.of(context).textTheme;
    final stats = loaded.value;
    final (headline, color) = dashboardHeadline(stats);

    // Bekleyenler, çalışanlardan önce: kullanıcının eli yalnızca onlara değebilir.
    final open = stats.recentTasks.where((task) => !task.isTerminal).toList()
      ..sort((a, b) {
        final byWaiting = (a.status == TaskStatus.waiting ? 0 : 1).compareTo(b.status == TaskStatus.waiting ? 0 : 1);
        return byWaiting != 0 ? byWaiting : b.startedAt.compareTo(a.startedAt);
      });
    final finished = stats.recentTasks.where((task) => task.isTerminal).take(6).toList();

    return ListView(
      physics: const AlwaysScrollableScrollPhysics(),
      padding: const EdgeInsets.only(top: Gap.xl, bottom: Gap.xl),
      children: [
        Padding(
          padding: const EdgeInsets.symmetric(horizontal: Gap.lg),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(headline, style: text.headlineMedium?.copyWith(color: color)),
              const SizedBox(height: Gap.xs),
              Text(_todayLine(stats), style: text.bodyMedium?.copyWith(color: AtnColors.textMuted)),
            ],
          ),
        ),
        if (loaded.offline) ...[
          const SizedBox(height: Gap.sm),
          OfflineNotice('Sunucuya ulaşılamıyor, ${formatAgo(loaded.at)} alınan bilgiler gösteriliyor.'),
        ],
        if (stats.undelivered > 0) ...[const SizedBox(height: Gap.md), _UndeliveredNotice(stats)],
        const SizedBox(height: Gap.xl),
        Padding(
          padding: const EdgeInsets.symmetric(horizontal: Gap.lg),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Row(
                children: [
                  Expanded(
                    child: Text('Son 12 saat', style: text.titleSmall?.copyWith(color: AtnColors.textMuted)),
                  ),
                  const _LiveIndicator(),
                ],
              ),
              const SizedBox(height: Gap.md),
              TimelineStrip(tasks: stats.recentTasks),
            ],
          ),
        ),
        if (open.isNotEmpty) ...[const SectionHeader('Şu an'), for (final task in open) TaskRow(task)],
        if (finished.isNotEmpty) ...[const SectionHeader('Son bitenler'), for (final task in finished) TaskRow(task)],
        if (stats.recentTasks.isEmpty)
          const MessageView(
            icon: Icons.inbox_outlined,
            title: 'Henüz görev yok',
            detail: 'Bilgisayarında bir agent çalıştırdığında burada görünür.',
          ),
      ],
    );
  }

  static String _todayLine(DashboardStats stats) => [
    'Bugün ${stats.todayCount} görev',
    if (stats.recentTasks.any((task) => task.isTerminal)) 'genel başarı %${(stats.successRate * 100).round()}',
    if (stats.tokensToday > 0) '${formatCount(stats.tokensToday)} token',
  ].join(' · ');
}

class _UndeliveredNotice extends StatelessWidget {
  const _UndeliveredNotice(this.stats);

  final DashboardStats stats;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final reason = stats.undeliveredReason;

    return Padding(
      padding: const EdgeInsets.symmetric(horizontal: Gap.lg),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          const Icon(Icons.notification_important_outlined, size: 20, color: AtnColors.failed),
          const SizedBox(width: Gap.sm),
          Expanded(
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Text('Son 24 saatte ${stats.undelivered} bildirim gönderilemedi', style: text.bodyMedium),
                if (reason != null)
                  Text(
                    reason,
                    maxLines: 2,
                    overflow: TextOverflow.ellipsis,
                    style: text.bodySmall?.copyWith(color: AtnColors.textMuted),
                  ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

class _LiveIndicator extends ConsumerWidget {
  const _LiveIndicator();

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final connected = ref.watch(liveProvider.select((live) => live.connected));

    return Row(
      children: [
        Icon(
          connected ? Icons.sensors : Icons.sensors_off,
          size: 16,
          color: connected ? AtnColors.text : AtnColors.textMuted,
        ),
        const SizedBox(width: Gap.xs),
        Text(
          connected ? 'Canlı' : 'Bağlanıyor',
          style: Theme.of(context).textTheme.bodySmall?.copyWith(color: AtnColors.textMuted),
        ),
      ],
    );
  }
}
