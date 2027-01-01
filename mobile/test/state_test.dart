import 'package:atn_mobile/data/api_client.dart';
import 'package:atn_mobile/data/session.dart';
import 'package:atn_mobile/push/push_controller.dart';
import 'package:atn_mobile/state/data_providers.dart';
import 'package:atn_mobile/state/session_controller.dart';
import 'package:dio/dio.dart';
import 'package:fake_async/fake_async.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';

import 'support.dart';

void main() {
  late FakeServer server;
  late MemorySessionStore store;
  late FakePushMessaging push;

  Future<ProviderContainer> container({Session? session}) async {
    store.saved = session;
    return ProviderContainer.test(
      retry: (_, _) => null,
      overrides: await testOverrides(fake: server, session: session, store: store, push: push),
    );
  }

  setUp(() {
    server = FakeServer()
      ..json('GET /api/devices/push-config', pushConfigJson)
      ..json('POST /api/devices', {'id': 'cihaz-1', 'name': 'Pixel 7', 'isEnabled': true})
      ..json('DELETE /api/devices/cihaz-1', null, status: 204)
      ..json('DELETE /api/api-keys/current', null, status: 204);
    store = MemorySessionStore();
    push = FakePushMessaging();
  });

  group('giriş', () {
    test('parolayla girişte telefona özel anahtar alınır, oturum kapatılır', () async {
      server
        ..json(
          'POST /api/auth/login',
          {'id': 'u'},
          headers: {
            'set-cookie': ['__Host-atn=abc; path=/; secure; httponly'],
          },
        )
        ..json('POST /api/api-keys', {'id': 'k', 'key': 'atn_yeni'}, status: 201)
        ..json('POST /api/auth/logout', null, status: 204);
      final ref = await container();

      await ref
          .read(sessionProvider.notifier)
          .signInWithPassword(server: 'atn.test', email: ' a@b.c ', password: 'gizli');

      expect(server.calls, ['POST /api/auth/login', 'POST /api/api-keys', 'POST /api/auth/logout']);
      expect(server.requests[1].headers['Cookie'], '__Host-atn=abc');
      expect(server.requests[1].body, {'name': 'Mobil: Pixel 7', 'scopes': 'TaskRead, TaskWrite'});
      expect(server.requests[2].headers['Cookie'], '__Host-atn=abc');

      expect(store.saved!.apiKey, 'atn_yeni');
      expect(store.saved!.ownsKey, isTrue);
      expect('${store.saved!.toJson()}', isNot(contains('gizli')));
    });

    test('yanlış parola anlaşılır söylenir, oturum açılmaz', () async {
      server.json('POST /api/auth/login', null, status: 401);
      final ref = await container();

      await expectLater(
        ref.read(sessionProvider.notifier).signInWithPassword(server: 'atn.test', email: 'a@b.c', password: 'x'),
        throwsA(isA<ApiException>().having((e) => e.message, 'mesaj', 'E-posta ya da parola yanlış.')),
      );
      expect(store.saved, isNull);
      expect(ref.read(signInNoticeProvider), isNull);
    });

    test('geçersiz anahtar kaydedilmez', () async {
      server.json('GET /api/dashboard/stats', null, status: 401);
      final ref = await container();

      await expectLater(
        ref.read(sessionProvider.notifier).signInWithKey(server: 'atn.test', apiKey: 'atn_x'),
        throwsA(isA<ApiException>()),
      );
      expect(store.saved, isNull);
    });
  });

  group('çıkış', () {
    test('cihaz kaydı silinir ve uygulamanın ürettiği anahtar iptal edilir', () async {
      final ref = await container(session: testSession);
      await ref.read(pushProvider.notifier).start();
      await pumpEventQueue();

      expect(await ref.read(sessionProvider.notifier).signOut(), isTrue);

      expect(server.calls, containsAllInOrder(['DELETE /api/devices/cihaz-1', 'DELETE /api/api-keys/current']));
      expect(push.unregistered, isTrue);
      expect(store.saved, isNull);
      expect(ref.read(sessionProvider), isNull);
    });

    test('elle yapıştırılan anahtar iptal edilmez', () async {
      final ref = await container(
        session: Session(server: Uri.parse('https://atn.test'), apiKey: 'paylasilan', ownsKey: false),
      );

      await ref.read(sessionProvider.notifier).signOut();

      expect(server.calls, isNot(contains('DELETE /api/api-keys/current')));
    });

    test('sunucuya ulaşılamasa da telefon tarafı kapanır ve bu bildirilir', () async {
      final ref = await container(session: testSession);
      await ref.read(pushProvider.notifier).start();
      await pumpEventQueue();
      server.offline = true;

      expect(await ref.read(sessionProvider.notifier).signOut(), isFalse);
      expect(push.unregistered, isTrue);
      expect(store.saved, isNull);
    });

    test('önbellek sonraki hesaba kalmaz', () async {
      server.json('GET /api/dashboard/stats', statsJson());
      final ref = await container(session: testSession);
      ref.listen(dashboardProvider, (_, _) {});
      await ref.read(dashboardProvider.future);
      expect(ref.read(cacheProvider).read('dashboard'), isNotNull);

      await ref.read(sessionProvider.notifier).signOut();

      expect(ref.read(cacheProvider).read('dashboard'), isNull);
    });
  });

  test('panelden iptal edilen anahtar oturumu kapatır', () async {
    server.json('GET /api/tasks/x', null, status: 401);
    final ref = await container(session: testSession);

    await expectLater(ref.read(apiProvider).task('x'), throwsA(isA<ApiException>()));
    await pumpEventQueue();

    expect(ref.read(sessionProvider), isNull);
    expect(ref.read(signInNoticeProvider), contains('geçerli değil'));
  });

  group('bildirim kaydı', () {
    test('telefon kurulum kimliğiyle kaydedilir', () async {
      final ref = await container(session: testSession);
      await ref.read(pushProvider.notifier).start();
      await pumpEventQueue();

      final state = ref.read(pushProvider);
      expect(state.phase, PushPhase.ready);
      expect(state.deviceId, 'cihaz-1');
      expect(server.requests.firstWhere((request) => request.key == 'POST /api/devices').body, {
        'token': 'kurulum-1',
        'name': 'Pixel 7',
        'platform': 'android',
      });
    });

    test('kimlik değişince yenisi kaydedilir, eskisi silinir', () async {
      final ref = await container(session: testSession);
      await ref.read(pushProvider.notifier).start();
      await pumpEventQueue();

      server.json('POST /api/devices', {'id': 'cihaz-2', 'name': 'Pixel 7', 'isEnabled': true});
      push.onRegistered('kurulum-2');
      await pumpEventQueue();

      expect(ref.read(pushProvider).deviceId, 'cihaz-2');
      expect(server.calls, contains('DELETE /api/devices/cihaz-1'));
    });

    test('Firebase kimliği yeniden bildirmese de bilinen kayıt tazelenir', () async {
      final ref = await container(session: testSession);
      await ref.read(pushProvider.notifier).start();
      await pumpEventQueue();
      ref.invalidate(pushProvider);
      push.installationId = null;

      await ref.read(pushProvider.notifier).start();
      await pumpEventQueue();

      expect(ref.read(pushProvider).phase, PushPhase.ready);
    });

    test('sunucuda Firebase yoksa Firebase hiç başlatılmaz', () async {
      server.json('GET /api/devices/push-config', {'enabled': false});
      final ref = await container(session: testSession);
      await ref.read(pushProvider.notifier).start();

      expect(ref.read(pushProvider).phase, PushPhase.notConfigured);
      expect(push.config, isNull);
    });

    test('Firebase yanıt vermezse beklemekte takılı kalınmaz, yeniden denenebilir', () async {
      push.hangs = true;
      final ref = await container(session: testSession);

      fakeAsync((clock) {
        ref.read(pushProvider.notifier).start();
        clock.elapse(PushController.registrationTimeout + const Duration(seconds: 1));
        expect(ref.read(pushProvider).phase, PushPhase.failed);

        push.hangs = false;
        ref.read(pushProvider.notifier).start();
        clock.elapse(const Duration(seconds: 1));
        expect(ref.read(pushProvider).phase, PushPhase.ready);
      });
    });

    test('izin verilmezse kayıt yapılmaz', () async {
      push.permission = false;
      final ref = await container(session: testSession);
      await ref.read(pushProvider.notifier).start();

      expect(ref.read(pushProvider).phase, PushPhase.denied);
      expect(server.calls, isNot(contains('POST /api/devices')));
    });
  });

  test('sunucuya ulaşılamazsa son liste gösterilir', () async {
    server.json('GET /api/tasks', pageJson([taskJson('1', title: 'Kayıtlı')]));
    final ref = await container(session: testSession);
    final provider = tasksProvider((filter: TaskFilter.all, search: ''));
    ref.listen(provider, (_, _) {});
    await ref.read(provider.future);

    server.offline = true;
    ref.invalidate(provider);
    final state = await ref.read(provider.future);

    expect(state.offline, isTrue);
    expect(state.items.single.title, 'Kayıtlı');
  });

  test('tazeleme açılmış sayfaları korur, yeni görevi başa koyar', () async {
    server.handlers['GET /api/tasks'] = (request) => request.uri.queryParameters['page'] == '2'
        ? FakeServer.reply(pageJson([taskJson('1')], page: 2))
        : FakeServer.reply(pageJson([taskJson('3'), taskJson('2')], hasNext: true));
    final ref = await container(session: testSession);
    final provider = tasksProvider((filter: TaskFilter.all, search: ''));
    ref.listen(provider, (_, _) {});
    await ref.read(provider.future);
    await ref.read(provider.notifier).loadMore();

    server.json('GET /api/tasks', pageJson([taskJson('4'), taskJson('3')], hasNext: true));
    await ref.read(provider.notifier).refresh();

    final state = ref.read(provider).requireValue;
    expect(state.items.map((task) => task.id), ['4', '3', '2', '1']);
    expect(state.hasNext, isFalse);
  });

  test('silinen bildirimden sonra sayfa kayması kayıt atlatmaz', () async {
    var stored = ['5', '4', '3', '2', '1'];
    server
      ..handlers['GET /api/notifications'] = ((request) {
        final page = int.parse(request.uri.queryParameters['page'] ?? '1');
        final rest = stored.skip((page - 1) * 2);
        return FakeServer.reply(
          pageJson(
            [
              for (final id in rest.take(2)) {'id': id},
            ],
            page: page,
            hasNext: rest.length > 2,
          ),
        );
      })
      ..handlers['DELETE /api/notifications/5'] = ((_) {
        stored = stored.sublist(1);
        return FakeServer.reply(null, status: 204);
      });
    final ref = await container(session: testSession);
    ref.listen(notificationsProvider, (_, _) {});
    final first = await ref.read(notificationsProvider.future);
    final list = ref.read(notificationsProvider.notifier);

    await list.delete(first.items.first);
    await list.loadMore();
    await list.loadMore();

    expect(ref.read(notificationsProvider).requireValue.items.map((item) => item.id), ['4', '3', '2', '1']);
  });

  test('canlı akış kalp atışını atlar, olayı çözer', () async {
    server.handlers['GET /api/tasks/stream'] = (_) => ResponseBody.fromString(
      ': ping\n\ndata: {"type":"updated","taskRunId":"7"}\n\n',
      200,
      headers: {
        Headers.contentTypeHeader: ['text/event-stream'],
      },
    );
    final ref = await container(session: testSession);
    var opened = false;

    final events = await ref.read(apiProvider).taskEvents(onOpen: () => opened = true).toList();

    expect(opened, isTrue);
    expect(events.single['taskRunId'], '7');
  });
}
