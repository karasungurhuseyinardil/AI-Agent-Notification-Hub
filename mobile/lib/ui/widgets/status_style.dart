import 'package:flutter/material.dart';

import '../../core/theme.dart';
import '../../data/models.dart';

/// Bir durumun adı, rengi ve simgesi. Renk tek başına anlam taşımaz; yanında hep simge ya da
/// yazı bulunur.
class StatusStyle {
  const StatusStyle(this.label, this.color, this.icon);

  factory StatusStyle.of(TaskStatus status, {bool interrupted = false}) {
    // Kullanıcı durdurduğunda sunucu görevi başarılı sayar; "Başarılı" demek yanıltıcı olurdu.
    if (interrupted && status == TaskStatus.succeeded) {
      return const StatusStyle('Durduruldu', AtnColors.interrupted, Icons.stop_circle_outlined);
    }

    return switch (status) {
      TaskStatus.succeeded => const StatusStyle('Başarılı', AtnColors.succeeded, Icons.check_circle_outline),
      TaskStatus.failed => const StatusStyle('Hatalı', AtnColors.failed, Icons.error_outline),
      TaskStatus.running => const StatusStyle('Çalışıyor', AtnColors.running, Icons.play_circle_outline),
      TaskStatus.buildRunning => const StatusStyle('Derleniyor', AtnColors.running, Icons.build_circle_outlined),
      TaskStatus.testsRunning => const StatusStyle('Test ediliyor', AtnColors.running, Icons.science_outlined),
      TaskStatus.waiting => const StatusStyle('Seni bekliyor', AtnColors.waiting, Icons.front_hand_outlined),
      TaskStatus.pending => const StatusStyle('Sırada', AtnColors.neutral, Icons.schedule),
      TaskStatus.timedOut => const StatusStyle('Süre aşımı', AtnColors.timedOut, Icons.timer_off_outlined),
      TaskStatus.cancelled => const StatusStyle('İptal edildi', AtnColors.neutral, Icons.block),
      TaskStatus.unknown => const StatusStyle('Bilinmiyor', AtnColors.neutral, Icons.help_outline),
    };
  }

  factory StatusStyle.ofTask(TaskSummary task) => StatusStyle.of(task.status, interrupted: task.interrupted);

  final String label;
  final Color color;
  final IconData icon;
}
