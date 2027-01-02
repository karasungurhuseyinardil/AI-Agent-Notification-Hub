import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/format.dart';
import '../../core/theme.dart';
import '../../data/models.dart';
import '../../state/data_providers.dart';
import '../widgets/paged_list.dart';
import '../widgets/states.dart';
import '../widgets/swipe_to_delete.dart';
import 'task_detail_screen.dart';

class NotificationsScreen extends ConsumerStatefulWidget {
  const NotificationsScreen({super.key});

  @override
  ConsumerState<NotificationsScreen> createState() => _NotificationsScreenState();
}

class _NotificationsScreenState extends ConsumerState<NotificationsScreen> {
  final _openId = ValueNotifier<String?>(null);

  @override
  void dispose() {
    _openId.dispose();
    super.dispose();
  }

  Future<void> _delete(NotificationItem item) async {
    final messenger = ScaffoldMessenger.of(context);
    try {
      await ref.read(notificationsProvider.notifier).delete(item);
    } on Exception catch (error) {
      messenger.showSnackBar(SnackBar(content: Text('Bildirim silinemedi. ${messageOf(error)}')));
    }
  }

  Future<void> _confirmDelete(NotificationItem item) async {
    _openId.value = null;
    unawaited(HapticFeedback.mediumImpact());

    final confirmed =
        await showDialog<bool>(
          context: context,
          builder: (context) => AlertDialog(
            title: const Text('Bildirim silinsin mi?'),
            content: Text(item.title, maxLines: 3, overflow: TextOverflow.ellipsis),
            actions: [
              TextButton(onPressed: () => Navigator.pop(context, false), child: const Text('Vazgeç')),
              TextButton(
                onPressed: () => Navigator.pop(context, true),
                style: TextButton.styleFrom(foregroundColor: AtnColors.failed),
                child: const Text('Sil'),
              ),
            ],
          ),
        ) ??
        false;

    if (!confirmed || !mounted) {
      return;
    }

    await _delete(item);
  }

  @override
  Widget build(BuildContext context) => Column(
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
                  itemBuilder: (item) => SwipeToDelete(
                    key: ValueKey(item.id),
                    id: item.id,
                    openId: _openId,
                    onDelete: () => _delete(item),
                    child: _NotificationRow(item, onLongPress: () => _confirmDelete(item)),
                  ),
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
  const _NotificationRow(this.item, {required this.onLongPress});

  final NotificationItem item;
  final VoidCallback onLongPress;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final muted = text.bodySmall?.copyWith(color: AtnColors.textMuted);
    final taskRunId = item.taskRunId;

    return InkWell(
      onTap: taskRunId == null ? null : () => openTaskDetail(Navigator.of(context), taskRunId),
      onLongPress: onLongPress,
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
