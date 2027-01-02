import 'package:atn_mobile/app.dart';
import 'package:atn_mobile/data/models.dart';
import 'package:atn_mobile/data/session.dart';
import 'package:atn_mobile/state/live_controller.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:intl/date_symbol_data_local.dart';

import 'support.dart';

/// Arayüz testlerinde ağ döngüsü çalışmaz.
class _QuietLive extends LiveController {
  @override
  void resume() {}

  @override
  void pause() {}
}

void main() {
  late FakeServer server;

  setUpAll(() => initializeDateFormatting('tr'));

  setUp(() {
    server = FakeServer()
      ..json('GET /api/devices/push-config', {'enabled': false})
      ..json('GET /api/notifications', pageJson([]));
  });

  Future<void> pumpApp(WidgetTester tester, {Session? session, FakePushMessaging? push}) async {
    tester.view.physicalSize = const Size(1080, 2400);
    tester.view.devicePixelRatio = 2.625;
    addTearDown(tester.view.reset);

    final overrides = await testOverrides(fake: server, session: session, push: push);
    await tester.pumpWidget(
      ProviderScope(
        retry: (_, _) => null,
        overrides: [...overrides, liveProvider.overrideWith(_QuietLive.new)],
        child: const AtnApp(),
      ),
    );
    await settle(tester);
  }

  testWidgets('özet önce bekleyen görevi söyler, şeritten göreve gidilir', (tester) async {
    final running = taskJson('1', title: 'Testleri yaz', status: 'Running');
    final waiting = taskJson('2', title: 'Migration onayı', status: 'Waiting');
    final failed = taskJson(
      '3',
      title: 'Derleme',
      status: 'Failed',
      startedAt: DateTime.now().subtract(const Duration(hours: 5)),
      extra: {'errorMessage': 'CS0103'},
    );
    server
      ..json('GET /api/dashboard/stats', statsJson(active: 2, waiting: 1, tasks: [running, waiting, failed]))
      ..json('GET /api/tasks/3', {...failed, 'errorFile': 'Program.cs', 'errorLine': 42, 'statusHistory': <Object>[]})
      ..json('GET /api/tasks/3/logs', <Object>[]);

    await pumpApp(tester, session: testSession);

    expect(find.text('1 görev seni bekliyor'), findsOneWidget);
    expect(
      tester.getTopLeft(find.text('Migration onayı')).dy,
      lessThan(tester.getTopLeft(find.text('Testleri yaz')).dy),
    );

    await tester.tap(find.text('Derleme'));
    await settle(tester);

    expect(find.text('Program.cs:42'), findsOneWidget);
    expect(find.text('Takibi iptal et'), findsNothing);
  });

  testWidgets('uygulamaya her bakışta çekmecedeki bildirimler temizlenir', (tester) async {
    server.json('GET /api/dashboard/stats', statsJson());
    final push = FakePushMessaging();

    await pumpApp(tester, session: testSession, push: push);
    expect(push.cleared, 1);

    for (final state in [AppLifecycleState.inactive, AppLifecycleState.hidden]) {
      tester.binding.handleAppLifecycleStateChanged(state);
    }
    expect(push.cleared, 2);

    for (final state in [AppLifecycleState.inactive, AppLifecycleState.resumed]) {
      tester.binding.handleAppLifecycleStateChanged(state);
    }
    expect(push.cleared, 3);
    await settle(tester);
  });

  Json notice(String id, String title, {String? taskRunId}) => {
    'id': id,
    'taskRunId': ?taskRunId,
    'channel': 'MobileApp',
    'title': title,
    'body': 'Görev tamamlandı',
    'status': 'Sent',
    'createdAt': DateTime.now().toUtc().toIso8601String(),
  };

  testWidgets('özet gönderilemeyen bildirimleri nedeniyle söyler', (tester) async {
    server.json('GET /api/dashboard/stats', {
      ...statsJson(),
      'notifications': {'recentlyFailed': 3, 'recentError': 'kota doldu'},
    });
    await pumpApp(tester, session: testSession);

    expect(find.text('Son 24 saatte 3 bildirim gönderilemedi'), findsOneWidget);
    expect(find.text('kota doldu'), findsOneWidget);
  });

  testWidgets('sayfalar kaydırarak değişir', (tester) async {
    server
      ..json('GET /api/dashboard/stats', statsJson())
      ..json('GET /api/tasks', pageJson([]))
      ..json('GET /api/notifications', pageJson([notice('n1', 'Birinci')]));
    await pumpApp(tester, session: testSession);
    int selected() => tester.widget<NavigationBar>(find.byType(NavigationBar)).selectedIndex;

    await tester.fling(find.byType(PageView), const Offset(-300, 0), 1200);
    await settle(tester);
    expect(selected(), 1);

    await tester.tap(find.text('Bildirimler'));
    await settle(tester);
    expect(selected(), 2);

    // Kapalı satırda sağa çekiş sayfayı değiştirir.
    await tester.fling(find.text('Birinci'), const Offset(300, 0), 1200);
    await settle(tester);
    expect(selected(), 1);
  });

  testWidgets('bildirim sola kaydırılıp silinir, silinemezse geri gelir', (tester) async {
    final push = FakePushMessaging();
    server
      ..json('GET /api/dashboard/stats', statsJson())
      ..json('GET /api/notifications', pageJson([notice('n1', 'Birinci', taskRunId: 't1'), notice('n2', 'İkinci')]))
      ..json('DELETE /api/notifications/n1', null, status: 204)
      ..json('DELETE /api/notifications/n2', {'title': 'Sunucu hatası'}, status: 500);
    await pumpApp(tester, session: testSession, push: push);
    await tester.tap(find.text('Bildirimler'));
    await settle(tester);
    final trash = find.byIcon(Icons.delete_outline);
    expect(trash, findsNothing);

    await tester.drag(find.text('Birinci'), const Offset(-120, 0));
    await settle(tester);
    expect(trash, findsOneWidget);
    expect(server.calls.where((call) => call.startsWith('DELETE')), isEmpty);

    // İkinci satır açılınca ilki kapanır.
    await tester.drag(find.text('İkinci'), const Offset(-120, 0));
    await settle(tester);
    expect(trash, findsOneWidget);

    await tester.tap(trash);
    await settle(tester);
    expect(find.text('İkinci'), findsOneWidget);
    expect(find.textContaining('Bildirim silinemedi'), findsOneWidget);
    expect(push.cancelledTags, isEmpty);

    await tester.drag(find.text('Birinci'), const Offset(-120, 0));
    await settle(tester);
    await tester.tap(trash);
    await settle(tester);
    expect(find.text('Birinci'), findsNothing);
    expect(server.calls, contains('DELETE /api/notifications/n1'));
    expect(push.cancelledTags, ['t1']);
  });

  testWidgets('bildirime basılı tutunca onay ile silinir', (tester) async {
    final push = FakePushMessaging();
    server
      ..json('GET /api/dashboard/stats', statsJson())
      ..json('GET /api/notifications', pageJson([notice('n1', 'Birinci'), notice('n2', 'İkinci')]))
      ..json('DELETE /api/notifications/n1', null, status: 204);
    await pumpApp(tester, session: testSession, push: push);
    await tester.tap(find.text('Bildirimler'));
    await settle(tester);

    // Vazgeçilirse silinmez.
    await tester.longPress(find.text('Birinci'));
    await settle(tester);
    expect(find.text('Bildirim silinsin mi?'), findsOneWidget);
    await tester.tap(find.text('Vazgeç'));
    await settle(tester);
    expect(find.text('Birinci'), findsOneWidget);
    expect(server.calls.where((call) => call.startsWith('DELETE')), isEmpty);
    expect(push.cancelledTags, isEmpty);

    // Onaylanınca silinir ve çekmeceden kaldırılır.
    await tester.longPress(find.text('Birinci'));
    await settle(tester);
    await tester.tap(find.text('Sil'));
    await settle(tester);
    expect(find.text('Birinci'), findsNothing);
    expect(find.text('İkinci'), findsOneWidget);
    expect(server.calls, contains('DELETE /api/notifications/n1'));
    expect(push.cancelledTags, ['n1']);
  });

  testWidgets('görev silinince çekmecedeki bildirimi de kaldırılır', (tester) async {
    final push = FakePushMessaging();
    final task = taskJson('t9', title: 'Silinecek görev', status: 'Succeeded');
    server
      ..json('GET /api/dashboard/stats', statsJson(tasks: [task]))
      ..json('GET /api/tasks/t9', {...task, 'statusHistory': <Object>[]})
      ..json('GET /api/tasks/t9/logs', <Object>[])
      ..json('DELETE /api/tasks/t9', null, status: 204);
    await pumpApp(tester, session: testSession, push: push);

    await tester.tap(find.text('Silinecek görev'));
    await settle(tester);
    await tester.tap(find.byTooltip('Görevi sil'));
    await settle(tester);
    await tester.tap(find.text('Sil'));
    await settle(tester);

    expect(server.calls, contains('DELETE /api/tasks/t9'));
    expect(push.cancelledTags, ['t9']);
  });

  testWidgets('görev listesinde süzgeç ve arama sunucuya gider', (tester) async {
    server
      ..json('GET /api/dashboard/stats', statsJson())
      ..json('GET /api/tasks', pageJson([]));
    await pumpApp(tester, session: testSession);

    await tester.tap(find.text('Görevler'));
    await settle(tester);
    await tester.tap(find.text('Seni bekliyor'));
    await settle(tester);
    await tester.enterText(find.byType(TextField), 'auth');
    await tester.pump(const Duration(milliseconds: 400));
    await settle(tester);

    final last = server.requests.lastWhere((request) => request.key == 'GET /api/tasks');
    expect(last.uri.queryParameters, containsPair('status', 'Waiting'));
    expect(last.uri.queryParameters, containsPair('search', 'auth'));
    expect(find.text('Uyan görev yok'), findsOneWidget);
  });

  testWidgets('sunucuda Firebase yoksa ayarlar bunu söyler', (tester) async {
    server.json('GET /api/dashboard/stats', statsJson());
    await pumpApp(tester, session: testSession);

    await tester.tap(find.text('Ayarlar'));
    await settle(tester);

    expect(find.text('Sunucuda kurulu değil'), findsOneWidget);
    expect(find.text('Deneme bildirimi gönder'), findsNothing);
  });

  testWidgets('giriş ekranı şifresiz internet adresini reddeder', (tester) async {
    await pumpApp(tester);

    await tester.enterText(find.widgetWithText(TextField, 'Sunucu adresi'), 'http://atn.ornek.com');
    await tester.enterText(find.widgetWithText(TextField, 'E-posta'), 'a@b.c');
    await tester.enterText(find.widgetWithText(TextField, 'Parola'), 'x');
    await tester.tap(find.text('Bağlan'));
    await settle(tester);

    expect(find.textContaining('https:// kullanın'), findsOneWidget);
    expect(server.requests, isEmpty);
  });

  testWidgets('büyük yazı boyutunda ekranlar taşmaz', (tester) async {
    tester.platformDispatcher.textScaleFactorTestValue = 1.8;
    addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
    final task = taskJson('1', title: 'Çok uzun bir görev başlığı ' * 4, status: 'Running');
    server
      ..json('GET /api/dashboard/stats', statsJson(active: 1, tasks: [task]))
      ..json('GET /api/tasks', pageJson([task]));
    await pumpApp(tester, session: testSession);

    for (final tab in ['Görevler', 'Bildirimler', 'Ayarlar']) {
      await tester.tap(find.text(tab).last);
      await settle(tester);
      expect(tester.takeException(), isNull, reason: tab);
    }
  });
}

/// `pumpAndSettle` kullanılmaz: süren görevin sayacı hiç durulmaz.
Future<void> settle(WidgetTester tester) async {
  for (var i = 0; i < 12; i++) {
    await tester.pump(const Duration(milliseconds: 50));
  }
}
