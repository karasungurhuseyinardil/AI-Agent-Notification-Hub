import 'package:flutter/material.dart';

import '../../core/format.dart';
import '../../core/theme.dart';
import '../../data/models.dart';
import '../screens/task_detail_screen.dart';
import 'live_duration.dart';
import 'status_style.dart';

/// Listedeki tek görev satırı.
class TaskRow extends StatelessWidget {
  const TaskRow(this.task, {super.key});

  final TaskSummary task;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final style = StatusStyle.ofTask(task);
    final subtitle = [
      style.label,
      if (task.project?.isNotEmpty ?? false) task.project!,
      if (task.isTerminal) formatAgo(task.completedAt ?? task.startedAt),
    ].join(' · ');

    return InkWell(
      onTap: () => openTaskDetail(Navigator.of(context), task.id),
      child: Padding(
        padding: const EdgeInsets.symmetric(horizontal: Gap.lg, vertical: Gap.md),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Icon(style.icon, color: style.color, size: 22),
            const SizedBox(width: Gap.md),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(task.title, maxLines: 2, overflow: TextOverflow.ellipsis, style: text.titleMedium),
                  const SizedBox(height: 2),
                  Text(
                    subtitle,
                    maxLines: 1,
                    overflow: TextOverflow.ellipsis,
                    style: text.bodySmall?.copyWith(color: AtnColors.textMuted),
                  ),
                  if (task.status == TaskStatus.failed && (task.errorMessage?.isNotEmpty ?? false)) ...[
                    const SizedBox(height: Gap.xs),
                    Text(
                      task.errorMessage!,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: text.bodySmall?.copyWith(color: AtnColors.failed),
                    ),
                  ],
                ],
              ),
            ),
            const SizedBox(width: Gap.md),
            Padding(
              padding: const EdgeInsets.only(top: 2),
              child: LiveDuration(task, style: text.bodySmall?.copyWith(color: AtnColors.textMuted)),
            ),
          ],
        ),
      ),
    );
  }
}
