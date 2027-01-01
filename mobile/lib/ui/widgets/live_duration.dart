import 'dart:async';

import 'package:flutter/material.dart';

import '../../core/format.dart';
import '../../data/models.dart';

/// Görevin süresi; görev sürüyorsa her saniye ilerler.
class LiveDuration extends StatefulWidget {
  const LiveDuration(this.task, {super.key, this.style});

  final TaskSummary task;
  final TextStyle? style;

  @override
  State<LiveDuration> createState() => _LiveDurationState();
}

class _LiveDurationState extends State<LiveDuration> {
  Timer? _timer;

  @override
  void initState() {
    super.initState();
    _syncTimer();
  }

  @override
  void didUpdateWidget(LiveDuration oldWidget) {
    super.didUpdateWidget(oldWidget);
    _syncTimer();
  }

  @override
  void dispose() {
    _timer?.cancel();
    super.dispose();
  }

  void _syncTimer() {
    if (widget.task.isTerminal) {
      _timer?.cancel();
      _timer = null;
    } else {
      _timer ??= Timer.periodic(const Duration(seconds: 1), (_) => setState(() {}));
    }
  }

  @override
  Widget build(BuildContext context) {
    final task = widget.task;
    final end = task.completedAt ?? DateTime.now();
    final duration = task.isTerminal && task.durationMs != null
        ? Duration(milliseconds: task.durationMs!)
        : end.difference(task.startedAt);

    return Text(formatDuration(duration), style: widget.style ?? Theme.of(context).textTheme.bodySmall);
  }
}
