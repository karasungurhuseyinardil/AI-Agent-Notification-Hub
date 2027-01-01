import 'package:atn_mobile/core/format.dart';
import 'package:atn_mobile/core/server_address.dart';
import 'package:atn_mobile/data/models.dart';
import 'package:atn_mobile/ui/widgets/timeline_strip.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:intl/date_symbol_data_local.dart';

void main() {
  setUpAll(() => initializeDateFormatting('tr'));

  group('sunucu adresi', () {
    test('şema yazılmamışsa internet https, yerel ağ http olur', () {
      expect('${parseServerAddress(' atn.ornek.com ')}', 'https://atn.ornek.com');
      expect('${parseServerAddress('192.168.1.20:5130')}', 'http://192.168.1.20:5130');
      expect('${parseServerAddress('localhost:5130')}', 'http://localhost:5130');
    });

    test('yol ve sondaki eğik çizgi atılır', () {
      expect('${parseServerAddress('https://atn.ornek.com/tasks/')}', 'https://atn.ornek.com');
    });

    test('internetteki sunucuya şifresiz bağlanılmaz', () {
      expect(() => parseServerAddress('http://atn.ornek.com'), throwsFormatException);
      expect(() => parseServerAddress('http://8.8.8.8'), throwsFormatException);
      expect(() => parseServerAddress('http://172.32.0.1'), throwsFormatException);
      expect(() => parseServerAddress('http://10.0.0.5.ornek.com'), throwsFormatException);
    });

    test('adres olmayan metin reddedilir', () {
      expect(() => parseServerAddress(''), throwsFormatException);
      expect(() => parseServerAddress('ftp://atn.local'), throwsFormatException);
      expect(() => parseServerAddress('iki kelime'), throwsFormatException);
    });
  });

  group('biçimler', () {
    test('süre', () {
      expect(formatDuration(const Duration(seconds: 42)), '42 sn');
      expect(formatDuration(const Duration(minutes: 4, seconds: 12)), '4 dk 12 sn');
      expect(formatDuration(const Duration(hours: 2)), '2 sa');
      expect(formatDuration(const Duration(seconds: -3)), '0 sn');
    });

    test('gün başlığı ay başında da dünü tanır', () {
      final now = DateTime(2027, 3, 1, 0, 10);
      expect(formatDay(now, now: now), 'Bugün');
      expect(formatDay(DateTime(2027, 2, 28, 23, 59), now: now), 'Dün');
    });

    test('kısaltılmış sayı', () {
      expect(formatCount(950), '950');
      expect(formatCount(12400), '12,4 B');
      expect(formatCount(3100000), '3,1 Mn');
    });
  });

  test('tanınmayan durum uygulamayı düşürmez', () {
    expect(TaskStatus.parse('TimedOut'), TaskStatus.timedOut);
    expect(TaskStatus.parse('YeniDurum'), TaskStatus.unknown);
    expect(TaskStatus.testsRunning.wireName, 'TestsRunning');
  });

  group('zaman şeridi', () {
    final now = DateTime(2027, 1, 1, 12);
    const window = Duration(hours: 12);

    TaskSummary task(String id, int startMinutesAgo, int? endMinutesAgo) => TaskSummary(
      id: id,
      title: id,
      status: endMinutesAgo == null ? TaskStatus.running : TaskStatus.succeeded,
      startedAt: now.subtract(Duration(minutes: startMinutesAgo)),
      completedAt: endMinutesAgo == null ? null : now.subtract(Duration(minutes: endMinutesAgo)),
      isTerminal: endMinutesAgo != null,
    );

    test('aynı anda çalışanlar ayrı satıra, art arda olanlar aynı satıra düşer', () {
      final segments = layoutTimeline(
        [task('a', 300, 200), task('b', 250, 150), task('c', 100, 50)],
        now: now,
        window: window,
      );

      expect({for (final segment in segments) segment.task.id: segment.lane}, {'a': 0, 'b': 1, 'c': 0});
    });

    test('pencereden önce biten görünmez, sürmekte olan sağ kenara uzanır', () {
      final segments = layoutTimeline([task('eski', 900, 800), task('süren', 800, null)], now: now, window: window);

      expect(segments.single.task.id, 'süren');
      expect(segments.single.start, 0);
      expect(segments.single.end, 1);
    });

    test('satır sınırı aşılmaz', () {
      final segments = layoutTimeline(
        [for (var i = 0; i < 9; i++) task('$i', 100, 10)],
        now: now,
        window: window,
        maxLanes: 3,
      );

      expect(segments, hasLength(9));
      expect(segments.map((segment) => segment.lane).toSet(), {0, 1, 2});
    });
  });
}
