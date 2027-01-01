import 'package:intl/intl.dart';

/// `3 sn`, `4 dk 12 sn`, `1 sa 5 dk` biçiminde süre.
String formatDuration(Duration value) {
  if (value.isNegative) {
    return '0 sn';
  }
  if (value.inHours > 0) {
    final minutes = value.inMinutes % 60;
    return minutes == 0 ? '${value.inHours} sa' : '${value.inHours} sa $minutes dk';
  }
  if (value.inMinutes > 0) {
    final seconds = value.inSeconds % 60;
    return seconds == 0 ? '${value.inMinutes} dk' : '${value.inMinutes} dk $seconds sn';
  }
  return '${value.inSeconds} sn';
}

/// Yakın geçmişi göreli, daha eskisini tarihle yazar.
String formatAgo(DateTime time, {DateTime? now}) {
  final reference = now ?? DateTime.now();
  final elapsed = reference.difference(time);

  if (elapsed.inMinutes < 1) {
    return 'az önce';
  }
  if (elapsed.inMinutes < 60) {
    return '${elapsed.inMinutes} dk önce';
  }
  if (elapsed.inHours < 24) {
    return '${elapsed.inHours} sa önce';
  }
  return DateFormat('d MMM HH:mm', 'tr').format(time);
}

String formatClock(DateTime time) => DateFormat('HH:mm', 'tr').format(time);

String formatDateTime(DateTime time) => DateFormat('d MMMM yyyy HH:mm', 'tr').format(time);

/// Liste başlıkları: Bugün, Dün, sonra tarih.
String formatDay(DateTime time, {DateTime? now}) {
  final today = DateUtilsX.dayOf(now ?? DateTime.now());
  final day = DateUtilsX.dayOf(time);

  if (day == today) {
    return 'Bugün';
  }
  if (day == DateTime(today.year, today.month, today.day - 1)) {
    return 'Dün';
  }
  return DateFormat(day.year == today.year ? 'd MMMM EEEE' : 'd MMMM yyyy', 'tr').format(day);
}

/// `950`, `12,4 B`, `3,1 Mn` biçiminde kısaltılmış sayı.
String formatCount(int value) {
  if (value < 1000) {
    return '$value';
  }
  final (divisor, unit) = value < 1000000 ? (1000, 'B') : (1000000, 'Mn');
  return '${NumberFormat('#,##0.#', 'tr').format(value / divisor)} $unit';
}

abstract final class DateUtilsX {
  static DateTime dayOf(DateTime time) => DateTime(time.year, time.month, time.day);
}
