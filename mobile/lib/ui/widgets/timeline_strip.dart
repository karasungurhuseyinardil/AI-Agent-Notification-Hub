import 'dart:math';

import 'package:flutter/material.dart';

import '../../core/format.dart';
import '../../core/theme.dart';
import '../../data/models.dart';
import '../screens/task_detail_screen.dart';
import 'status_style.dart';

/// Şeritteki bir görev: [start] ve [end] pencerenin 0 ile 1 arasındaki oranı.
class TimelineSegment {
  const TimelineSegment({required this.task, required this.start, required this.end, required this.lane});

  final TaskSummary task;
  final double start;
  final double end;
  final int lane;
}

/// Çok kısa görevler de görünüp dokunulabilsin diye en küçük genişlik.
const _minWidth = 0.012;

/// Görevleri zaman penceresine yerleştirir. Aynı anda çalışanlar ayrı satırlara düşer;
/// [maxLanes] aşılırsa kalanlar en erken boşalan satıra konur.
List<TimelineSegment> layoutTimeline(
  List<TaskSummary> tasks, {
  required DateTime now,
  required Duration window,
  int maxLanes = 4,
}) {
  final from = now.subtract(window);
  double position(DateTime time) => time.difference(from).inMilliseconds / window.inMilliseconds;

  final visible = [
    for (final task in tasks)
      if ((task.completedAt ?? now).isAfter(from) && !task.startedAt.isAfter(now)) task,
  ]..sort((a, b) => a.startedAt.compareTo(b.startedAt));

  final laneEnds = <double>[];
  final segments = <TimelineSegment>[];

  for (final task in visible) {
    final start = min(max(0.0, position(task.startedAt)), 1 - _minWidth);
    final end = max(start + _minWidth, min(1.0, position(task.completedAt ?? now)));

    var lane = laneEnds.indexWhere((laneEnd) => laneEnd <= start);
    if (lane == -1) {
      if (laneEnds.length < maxLanes) {
        lane = laneEnds.length;
        laneEnds.add(end);
      } else {
        lane = laneEnds.indexOf(laneEnds.reduce(min));
      }
    }
    laneEnds[lane] = max(laneEnds[lane], end);
    segments.add(TimelineSegment(task: task, start: start, end: end, lane: lane));
  }

  return segments;
}

/// Son saatlerin özeti: her çubuk bir görev, rengi sonucu, uzunluğu süresi.
///
/// Parmağı şeritte gezdirmek altındaki görevi seçer, alttaki satır onu açar.
class TimelineStrip extends StatefulWidget {
  const TimelineStrip({required this.tasks, super.key, this.window = const Duration(hours: 12), this.now});

  final List<TaskSummary> tasks;
  final Duration window;

  /// Yalnızca testlerde verilir.
  final DateTime? now;

  @override
  State<TimelineStrip> createState() => _TimelineStripState();
}

class _TimelineStripState extends State<TimelineStrip> {
  static const double _laneHeight = 14;
  static const double _laneGap = 5;
  static const double _axisHeight = 22;

  String? _selectedId;

  void _select(Offset position, double width, List<TimelineSegment> segments) {
    TimelineSegment? nearest;
    var best = double.infinity;

    for (final segment in segments) {
      final x = position.dx / width;
      final dx = x < segment.start ? segment.start - x : max(0.0, x - segment.end);
      final laneCenter = segment.lane * (_laneHeight + _laneGap) + _laneHeight / 2;
      // Yatay yakınlık önceliklidir; satır yalnızca üst üste binenleri ayırır.
      final distance = dx * width + (position.dy - laneCenter).abs() * 0.4;
      if (distance < best) {
        best = distance;
        nearest = segment;
      }
    }

    if (nearest != null && nearest.task.id != _selectedId) {
      setState(() => _selectedId = nearest!.task.id);
    }
  }

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final now = widget.now ?? DateTime.now();
    final segments = layoutTimeline(widget.tasks, now: now, window: widget.window);
    final lanes = segments.fold(1, (count, segment) => max(count, segment.lane + 1));
    final height = lanes * (_laneHeight + _laneGap) + _axisHeight;

    final selected = segments.where((segment) => segment.task.id == _selectedId).firstOrNull?.task;
    final failed = segments.where((segment) => segment.task.status == TaskStatus.failed).length;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Semantics(
          label:
              'Son ${widget.window.inHours} saatte ${segments.length} görev'
              '${failed > 0 ? ', $failed hatalı' : ''}',
          child: LayoutBuilder(
            builder: (context, constraints) => GestureDetector(
              behavior: HitTestBehavior.opaque,
              onTapDown: (details) => _select(details.localPosition, constraints.maxWidth, segments),
              onHorizontalDragUpdate: (details) => _select(details.localPosition, constraints.maxWidth, segments),
              child: CustomPaint(
                size: Size(constraints.maxWidth, height),
                painter: _TimelinePainter(
                  segments: segments,
                  selectedId: selected?.id,
                  now: now,
                  window: widget.window,
                  labelStyle: text.bodySmall!.copyWith(color: AtnColors.textMuted, fontSize: 11),
                  laneHeight: _laneHeight,
                  laneGap: _laneGap,
                ),
              ),
            ),
          ),
        ),
        const SizedBox(height: Gap.sm),
        if (selected == null)
          Text(
            segments.isEmpty ? 'Bu sürede görev çalışmadı.' : 'Bir çubuğa dokun, görevi gör.',
            style: text.bodySmall?.copyWith(color: AtnColors.textMuted),
          )
        else
          InkWell(
            onTap: () => openTaskDetail(Navigator.of(context), selected.id),
            child: Row(
              children: [
                Icon(StatusStyle.ofTask(selected).icon, size: 18, color: StatusStyle.ofTask(selected).color),
                const SizedBox(width: Gap.sm),
                Text(formatClock(selected.startedAt), style: text.bodySmall),
                const SizedBox(width: Gap.sm),
                Expanded(
                  child: Text(selected.title, maxLines: 1, overflow: TextOverflow.ellipsis, style: text.titleSmall),
                ),
                const Icon(Icons.chevron_right, size: 20, color: AtnColors.textMuted),
              ],
            ),
          ),
      ],
    );
  }
}

class _TimelinePainter extends CustomPainter {
  const _TimelinePainter({
    required this.segments,
    required this.selectedId,
    required this.now,
    required this.window,
    required this.labelStyle,
    required this.laneHeight,
    required this.laneGap,
  });

  final List<TimelineSegment> segments;
  final String? selectedId;
  final DateTime now;
  final Duration window;
  final TextStyle labelStyle;
  final double laneHeight;
  final double laneGap;

  @override
  void paint(Canvas canvas, Size size) {
    final axisY = size.height - 20;
    _paintAxis(canvas, size, axisY);

    for (final segment in segments) {
      final top = segment.lane * (laneHeight + laneGap);
      final rect = RRect.fromLTRBR(
        segment.start * size.width,
        top,
        segment.end * size.width,
        top + laneHeight,
        const Radius.circular(3),
      );
      final color = StatusStyle.ofTask(segment.task).color;
      final isDimmed = selectedId != null && segment.task.id != selectedId;
      canvas.drawRRect(rect, Paint()..color = color.withValues(alpha: isDimmed ? 0.35 : 1));
    }
  }

  void _paintAxis(Canvas canvas, Size size, double axisY) {
    final line = Paint()
      ..color = AtnColors.line
      ..strokeWidth = 1;
    final from = now.subtract(window);

    // Üç saatte bir, saat başına denk gelen çizgiler.
    var tick = DateTime(from.year, from.month, from.day, from.hour + 1);
    while (tick.hour % 3 != 0) {
      tick = tick.add(const Duration(hours: 1));
    }

    for (; tick.isBefore(now); tick = tick.add(const Duration(hours: 3))) {
      final x = tick.difference(from).inMilliseconds / window.inMilliseconds * size.width;
      canvas.drawLine(Offset(x, 0), Offset(x, axisY), line);

      final label = TextPainter(
        text: TextSpan(text: formatClock(tick), style: labelStyle),
        textDirection: TextDirection.ltr,
      )..layout();
      final left = (x - label.width / 2).clamp(0.0, size.width - label.width);
      label.paint(canvas, Offset(left, axisY + 4));
      label.dispose();
    }

    canvas.drawLine(Offset(0, axisY), Offset(size.width, axisY), line);
  }

  @override
  bool shouldRepaint(_TimelinePainter old) =>
      old.segments != segments || old.selectedId != selectedId || old.now != now;
}
