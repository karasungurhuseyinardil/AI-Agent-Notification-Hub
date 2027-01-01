import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/format.dart';
import '../../core/theme.dart';
import '../../data/models.dart';
import '../../state/data_providers.dart';
import '../widgets/paged_list.dart';
import '../widgets/states.dart';
import 'task_detail_screen.dart';

class NotificationsScreen extends ConsumerWidget {
  const NotificationsScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) => Column(
    crossAxisAlignment: CrossAxisAlignment.stretch,
    children: [
      Padding(
        padding: const EdgeInsets.fromLTRB(Gap.lg, Gap.xl, Gap.lg, 0),
        child: Text('Bildirimler', style: Theme.of(context).textTheme.titleLarge),
      ),
      Expanded(
        child: AsyncBody(
          value: ref.watch(notificationsProvider),
          onRetry: () => ref.invalidate(notificationsProvider),
          builder: (state) => Column(
            children: [
              if (state.offline) const OfflineNotice('Sunucuya ulaşılamıyor. Son alınan liste gösteriliyor.'),
              Expanded(
                child: PagedDayList(
                  state: state,
                  dateOf: (item) => item.createdAt,
                  itemBuilder: _NotificationRow.new,
                  onRefresh: ref.read(notificationsProvider.notifier).refresh,
                  onLoadMore: ref.read(notificationsProvider.notifier).loadMore,
                  empty: const MessageView(
                    icon: Icons.notifications_none,
                    title: 'Henüz bildirim yok',
                    detail: 'Bir görev bittiğinde ya da seni beklediğinde burada listelenir.',
                  ),
                ),
              ),
            ],
          ),
        ),
      ),
    ],
  );
}

class _NotificationRow extends StatelessWidget {
  const _NotificationRow(this.item);

  final NotificationItem item;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final muted = text.bodySmall?.copyWith(color: AtnColors.textMuted);
    final taskRunId = item.taskRunId;

    return InkWell(
      onTap: taskRunId == null ? null : () => openTaskDetail(Navigator.of(context), taskRunId),
      child: Padding(
        padding: const EdgeInsets.symmetric(horizontal: Gap.lg, vertical: Gap.md),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Icon(
              item.isFailed ? Icons.notification_important_outlined : Icons.notifications_none,
              size: 22,
              color: item.isFailed ? AtnColors.failed : AtnColors.textMuted,
            ),
            const SizedBox(width: Gap.md),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(item.title, maxLines: 2, overflow: TextOverflow.ellipsis, style: text.titleMedium),
                  if (item.body.isNotEmpty) ...[
                    const SizedBox(height: 2),
                    Text(item.body, maxLines: 2, overflow: TextOverflow.ellipsis, style: muted),
                  ],
                  const SizedBox(height: Gap.xs),
                  Text(
                    item.isFailed ? 'Gönderilemedi: ${item.lastError ?? 'neden bilinmiyor'}' : _delivery(item),
                    style: item.isFailed ? muted?.copyWith(color: AtnColors.failed) : muted,
                  ),
                ],
              ),
            ),
            const SizedBox(width: Gap.md),
            Text(formatClock(item.createdAt), style: muted),
          ],
        ),
      ),
    );
  }

  static String _delivery(NotificationItem item) {
    final channel = item.channel == 'MobileApp' ? 'Bu uygulama' : item.channel;
    return switch (item.status) {
      'Sent' => '$channel · gönderildi',
      'Cancelled' => '$channel · iptal edildi',
      _ => '$channel · sırada',
    };
  }
}
