import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/format.dart';
import '../../core/theme.dart';
import '../../data/models.dart';
import '../../push/push_controller.dart';
import '../../state/data_providers.dart';
import '../../state/session_controller.dart';
import '../widgets/live_duration.dart';
import '../widgets/states.dart';
import '../widgets/status_style.dart';

void openTaskDetail(NavigatorState navigator, String id) =>
    navigator.push(MaterialPageRoute<void>(builder: (_) => TaskDetailScreen(id)));

class TaskDetailScreen extends ConsumerWidget {
  const TaskDetailScreen(this.id, {super.key});

  final String id;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final task = ref.watch(taskProvider(id));

    return Scaffold(
      appBar: AppBar(
        actions: [
          if (task.value != null)
            IconButton(
              onPressed: () => _delete(context, ref),
              icon: const Icon(Icons.delete_outline),
              tooltip: 'Görevi sil',
            ),
        ],
      ),
      body: AsyncBody(
        value: task,
        onRetry: () => ref.invalidate(taskProvider(id)),
        builder: (detail) => RefreshIndicator(
          onRefresh: () async {
            ref.invalidate(taskLogsProvider(id));
            ref.invalidate(taskProvider(id));
            await ref.read(taskProvider(id).future);
          },
          child: _TaskBody(detail),
        ),
      ),
    );
  }

  Future<void> _delete(BuildContext context, WidgetRef ref) async {
    final confirmed = await _confirm(
      context,
      title: 'Görev silinsin mi?',
      body: 'Günlüğü ve bildirim geçmişi de silinir. Geri alınamaz.',
      action: 'Sil',
    );
    if (!confirmed || !context.mounted) {
      return;
    }

    final navigator = Navigator.of(context);
    final messenger = ScaffoldMessenger.of(context);
    try {
      await ref.read(apiProvider).deleteTask(id);
      unawaited(ref.read(pushMessagingProvider).cancelNotification(id));
      navigator.pop();
      messenger.showSnackBar(const SnackBar(content: Text('Görev silindi.')));
    } on Exception catch (error) {
      messenger.showSnackBar(SnackBar(content: Text(messageOf(error))));
    }
  }
}

Future<bool> _confirm(
  BuildContext context, {
  required String title,
  required String body,
  required String action,
}) async =>
    await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text(title),
        content: Text(body),
        actions: [
          TextButton(onPressed: () => Navigator.pop(context, false), child: const Text('Vazgeç')),
          TextButton(
            onPressed: () => Navigator.pop(context, true),
            style: TextButton.styleFrom(foregroundColor: AtnColors.failed),
            child: Text(action),
          ),
        ],
      ),
    ) ??
    false;

class _TaskBody extends ConsumerStatefulWidget {
  const _TaskBody(this.detail);

  final TaskDetail detail;

  @override
  ConsumerState<_TaskBody> createState() => _TaskBodyState();
}

class _TaskBodyState extends ConsumerState<_TaskBody> {
  bool _cancelling = false;

  Future<void> _cancel() async {
    final confirmed = await _confirm(
      context,
      title: 'Görev iptal edilsin mi?',
      body: 'Yalnızca takip kapanır. Bilgisayarda çalışan agent durmaz.',
      action: 'İptal et',
    );
    if (!confirmed || !mounted) {
      return;
    }

    final messenger = ScaffoldMessenger.of(context);
    final id = widget.detail.summary.id;
    setState(() => _cancelling = true);
    try {
      await ref.read(apiProvider).cancelTask(id);
      ref.invalidate(taskProvider(id));
    } on Exception catch (error) {
      messenger.showSnackBar(SnackBar(content: Text(messageOf(error))));
    } finally {
      if (mounted) {
        setState(() => _cancelling = false);
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final detail = widget.detail;
    final task = detail.summary;
    final style = StatusStyle.ofTask(task);
    final result = detail.resultText?.trim() ?? '';
    final description = detail.description?.trim() ?? '';

    return ListView(
      physics: const AlwaysScrollableScrollPhysics(),
      padding: const EdgeInsets.fromLTRB(Gap.lg, 0, Gap.lg, Gap.xxl),
      children: [
        Row(
          children: [
            Icon(style.icon, size: 20, color: style.color),
            const SizedBox(width: Gap.sm),
            Text(style.label, style: text.titleMedium?.copyWith(color: style.color)),
            const SizedBox(width: Gap.sm),
            LiveDuration(task, style: text.bodyMedium?.copyWith(color: AtnColors.textMuted)),
          ],
        ),
        const SizedBox(height: Gap.sm),
        SelectableText(task.title, style: text.titleLarge),
        if (task.errorMessage?.isNotEmpty ?? false) ...[
          const SizedBox(height: Gap.lg),
          _ErrorBlock(task.errorMessage!, file: detail.errorFile, line: detail.errorLine),
        ],
        if (result.isNotEmpty) ...[const _Heading('Sonuç'), SelectableText(result, style: text.bodyLarge)],
        // Hook'lar başlığı istemin ilk satırından üretir; aynı cümle iki kez yazılmaz.
        if (description.isNotEmpty && description != task.title) ...[const _Heading('İstem'), _Expandable(description)],
        const _Heading('Ayrıntılar'),
        for (final (label, value) in _facts(detail)) _Fact(label, value),
        if (detail.history.length > 1) ...[
          const _Heading('Akış'),
          for (final change in detail.history) _HistoryRow(change),
        ],
        _Logs(task.id),
        if (!task.isTerminal) ...[
          const SizedBox(height: Gap.xl),
          OutlinedButton(onPressed: _cancelling ? null : _cancel, child: const Text('Takibi iptal et')),
        ],
      ],
    );
  }

  static List<(String, String)> _facts(TaskDetail detail) {
    final task = detail.summary;
    final cost = detail.costUsd;
    final tokens = detail.totalTokens ?? 0;

    return [
      ('Başladı', formatDateTime(task.startedAt)),
      if (task.completedAt != null) ('Bitti', formatDateTime(task.completedAt!)),
      if (task.project?.isNotEmpty ?? false) ('Proje', task.project!),
      if (task.branch?.isNotEmpty ?? false) ('Dal', task.branch!),
      if (detail.commitSha?.isNotEmpty ?? false)
        ('Commit', detail.commitSha!.substring(0, detail.commitSha!.length.clamp(0, 10))),
      if (detail.pullRequestUrl?.isNotEmpty ?? false) ('Pull request', detail.pullRequestUrl!),
      if (task.agentName?.isNotEmpty ?? false) ('Agent', task.agentName!),
      if (detail.aiModel?.isNotEmpty ?? false) ('Model', detail.aiModel!),
      if (task.machineName?.isNotEmpty ?? false) ('Bilgisayar', task.machineName!),
      if (detail.changedFileCount != null) ('Değişen dosya', '${detail.changedFileCount}'),
      if (detail.testsTotal != null) ('Testler', '${detail.testsPassed ?? 0}/${detail.testsTotal} geçti'),
      if (tokens > 0) ('Token', formatCount(tokens)),
      if (cost != null && cost > 0) ('Maliyet', '\$${cost.toStringAsFixed(2)}'),
    ];
  }
}

class _Heading extends StatelessWidget {
  const _Heading(this.label);

  final String label;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.only(top: Gap.xl, bottom: Gap.sm),
    child: Text(label, style: Theme.of(context).textTheme.titleSmall?.copyWith(color: AtnColors.textMuted)),
  );
}

class _ErrorBlock extends StatelessWidget {
  const _ErrorBlock(this.message, {this.file, this.line});

  final String message;
  final String? file;
  final int? line;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final location = file == null ? null : (line == null ? file! : '$file:$line');

    return Container(
      padding: const EdgeInsets.all(Gap.md),
      decoration: BoxDecoration(
        color: AtnColors.failed.withValues(alpha: 0.1),
        borderRadius: BorderRadius.circular(12),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          SelectableText(message, style: text.bodyMedium),
          if (location != null) ...[
            const SizedBox(height: Gap.sm),
            SelectableText(location, style: text.bodySmall?.copyWith(fontFamily: 'monospace')),
          ],
        ],
      ),
    );
  }
}

/// Uzun istemi dört satırda keser; dokununca açar.
class _Expandable extends StatefulWidget {
  const _Expandable(this.content);

  final String content;

  @override
  State<_Expandable> createState() => _ExpandableState();
}

class _ExpandableState extends State<_Expandable> {
  bool _open = false;

  @override
  Widget build(BuildContext context) => InkWell(
    onTap: () => setState(() => _open = !_open),
    child: Text(
      widget.content,
      maxLines: _open ? null : 4,
      overflow: _open ? null : TextOverflow.ellipsis,
      style: Theme.of(context).textTheme.bodyMedium,
    ),
  );
}

class _Fact extends StatelessWidget {
  const _Fact(this.label, this.value);

  final String label;
  final String value;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;

    return InkWell(
      onLongPress: () async {
        final messenger = ScaffoldMessenger.of(context);
        await Clipboard.setData(ClipboardData(text: value));
        messenger.showSnackBar(SnackBar(content: Text('$label kopyalandı.')));
      },
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: 6),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            SizedBox(
              width: 120,
              child: Text(label, style: text.bodyMedium?.copyWith(color: AtnColors.textMuted)),
            ),
            Expanded(child: Text(value, style: text.bodyMedium)),
          ],
        ),
      ),
    );
  }
}

class _HistoryRow extends StatelessWidget {
  const _HistoryRow(this.change);

  final StatusChange change;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final style = StatusStyle.of(change.to);

    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 6),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text(formatClock(change.at), style: text.bodySmall?.copyWith(color: AtnColors.textMuted)),
          const SizedBox(width: Gap.md),
          Icon(style.icon, size: 18, color: style.color),
          const SizedBox(width: Gap.sm),
          Expanded(
            child: Text(
              (change.note?.isNotEmpty ?? false) ? '${style.label}: ${change.note}' : style.label,
              style: text.bodyMedium,
            ),
          ),
        ],
      ),
    );
  }
}

class _Logs extends ConsumerWidget {
  const _Logs(this.taskId);

  final String taskId;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final logs = ref.watch(taskLogsProvider(taskId)).value ?? const [];
    if (logs.isEmpty) {
      return const SizedBox.shrink();
    }

    final text = Theme.of(context).textTheme;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        const _Heading('Günlük'),
        for (final log in logs)
          Padding(
            padding: const EdgeInsets.symmetric(vertical: 3),
            child: Text.rich(
              TextSpan(
                children: [
                  TextSpan(
                    text: '${formatClock(log.at)}  ',
                    style: const TextStyle(color: AtnColors.textMuted),
                  ),
                  TextSpan(
                    text: log.message,
                    style: log.isError ? const TextStyle(color: AtnColors.failed) : null,
                  ),
                ],
              ),
              style: text.bodySmall?.copyWith(fontFamily: 'monospace'),
            ),
          ),
      ],
    );
  }
}
