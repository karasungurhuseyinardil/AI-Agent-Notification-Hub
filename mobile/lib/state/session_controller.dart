import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:shared_preferences/shared_preferences.dart';

import '../core/server_address.dart';
import '../data/api_client.dart';
import '../data/json_cache.dart';
import '../data/session.dart';
import '../push/push_controller.dart';

typedef ApiClientFactory = ApiClient Function({required Uri server, String? apiKey, void Function()? onUnauthorized});

/// `main` içinde gerçek değerle geçersiz kılınır.
final preferencesProvider = Provider<SharedPreferencesWithCache>((ref) => throw UnimplementedError());

/// Açılışta okunan oturum; ilk kare giriş ekranıyla titremesin diye önceden yüklenir.
final initialSessionProvider = Provider<Session?>((ref) => null);

final deviceNameProvider = Provider<String>((ref) => 'Android');

final sessionStoreProvider = Provider<SessionStore>((ref) => const SecureSessionStore());

final cacheProvider = Provider<JsonCache>((ref) => JsonCache(ref.watch(preferencesProvider)));

final apiClientFactoryProvider = Provider<ApiClientFactory>(
  (ref) =>
      ({required server, apiKey, onUnauthorized}) =>
          ApiClient(server: server, apiKey: apiKey, onUnauthorized: onUnauthorized),
);

final sessionProvider = NotifierProvider<SessionController, Session?>(SessionController.new);

/// Açık oturumun istemcisi. Oturum yokken okunması programlama hatasıdır.
final apiProvider = Provider<ApiClient>((ref) {
  final session = ref.watch(sessionProvider);
  if (session == null) {
    throw StateError('Oturum açık değil.');
  }

  final client = ref.watch(apiClientFactoryProvider)(
    server: session.server,
    apiKey: session.apiKey,
    onUnauthorized: () => ref.read(sessionProvider.notifier).expire(session),
  );
  ref.onDispose(client.close);
  return client;
});

/// Giriş ekranında gösterilecek not (ör. anahtar panelden iptal edildi).
final signInNoticeProvider = NotifierProvider<SignInNotice, String?>(SignInNotice.new);

class SignInNotice extends Notifier<String?> {
  @override
  String? build() => null;

  void show(String? message) => state = message;
}

class SessionController extends Notifier<Session?> {
  @override
  Session? build() => ref.read(initialSessionProvider);

  Future<void> signInWithPassword({required String server, required String email, required String password}) async {
    final address = parseServerAddress(server);
    final client = ref.read(apiClientFactoryProvider)(server: address);

    try {
      final key = await client.createKeyWithPassword(
        email: email.trim(),
        password: password,
        deviceName: ref.read(deviceNameProvider),
      );
      await _open(Session(server: address, apiKey: key, ownsKey: true, account: email.trim()));
    } finally {
      client.close();
    }
  }

  Future<void> signInWithKey({required String server, required String apiKey}) async {
    final address = parseServerAddress(server);
    final client = ref.read(apiClientFactoryProvider)(server: address, apiKey: apiKey.trim());

    try {
      // Anahtar kaydedilmeden önce gerçekten çalıştığı görülür.
      await client.dashboardJson();
      await _open(Session(server: address, apiKey: apiKey.trim(), ownsKey: false));
    } finally {
      client.close();
    }
  }

  /// Telefonu sunucudan siler ve oturumu kapatır.
  ///
  /// Sunucuya ulaşılamasa da telefon tarafı kapanır. Dönen değer, sunucudaki kaydın da
  /// temizlendiğini söyler.
  Future<bool> signOut() async {
    final session = state;
    if (session == null) {
      return true;
    }

    // apiProvider bu denetleyiciye bağlı; buradan okunması döngü olur.
    final client = ref.read(apiClientFactoryProvider)(server: session.server, apiKey: session.apiKey);
    var cleaned = true;

    try {
      cleaned = await ref.read(pushProvider.notifier).unregister(client);
      if (session.ownsKey) {
        await client.revokeCurrentKey();
      }
    } on ApiException {
      cleaned = false;
    } finally {
      client.close();
    }

    await _close();
    return cleaned;
  }

  /// Sunucu anahtarı reddettiğinde çağrılır. Başka bir oturuma geçilmişse dokunmaz.
  Future<void> expire(Session session) async {
    if (!identical(state, session)) {
      return;
    }
    ref.read(signInNoticeProvider.notifier).show('Anahtar artık geçerli değil. Yeniden giriş yapın.');
    await _close();
  }

  Future<void> _open(Session session) async {
    await ref.read(sessionStoreProvider).write(session);
    ref.read(signInNoticeProvider.notifier).show(null);
    state = session;
  }

  Future<void> _close() async {
    state = null;
    await ref.read(sessionStoreProvider).clear();
    await ref.read(cacheProvider).clear();
  }
}
