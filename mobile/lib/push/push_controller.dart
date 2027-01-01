import 'dart:async';
import 'dart:convert';

import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../data/api_client.dart';
import '../data/models.dart';
import '../state/session_controller.dart';
import 'push_messaging.dart';

enum PushPhase {
  starting,

  /// Sunucuda Firebase ayarlanmamış; uygulama bildirimsiz çalışır.
  notConfigured,

  /// Kullanıcı Android bildirim iznini vermedi.
  denied,
  ready,
  failed,
}

class PushState {
  const PushState(this.phase, {this.deviceId, this.error});

  final PushPhase phase;
  final String? deviceId;
  final String? error;
}

final pushMessagingProvider = Provider<PushMessaging>((ref) => FirebasePushMessaging());

/// Bildirime dokununca açılacak görevi alan işlev; gezinme `app.dart` içinde bağlanır.
final openTaskProvider = Provider<void Function(String taskRunId)>((ref) => (_) {});

final pushProvider = NotifierProvider<PushController, PushState>(PushController.new);

/// Telefonu sunucuya kaydeder ve kaydı güncel tutar.
class PushController extends Notifier<PushState> {
  static const _configKey = 'push.config';
  static const _deviceKey = 'push.deviceId';
  static const _installationKey = 'push.installationId';

  static const registrationTimeout = Duration(seconds: 30);

  bool _running = false;
  Timer? _silenceTimer;

  @override
  PushState build() {
    ref.onDispose(() => _silenceTimer?.cancel());
    return const PushState(PushPhase.starting);
  }

  /// Giriş sonrasında ve uygulama öne her geldiğinde çağrılır; tekrarı zararsızdır.
  Future<void> start() async {
    if (_running) {
      return;
    }
    _running = true;
    if (state.phase != PushPhase.ready) {
      state = const PushState(PushPhase.starting);
    }

    try {
      final config = await _loadConfig();
      if (!config.isUsable) {
        state = const PushState(PushPhase.notConfigured);
        return;
      }

      final messaging = ref.read(pushMessagingProvider);
      await messaging.initialize(
        config,
        onOpenTask: ref.read(openTaskProvider),
        onRegistered: (installationId) => unawaited(_registered(installationId)),
      );

      if (!await messaging.requestPermission()) {
        state = const PushState(PushPhase.denied);
        return;
      }

      // Firebase'e ulaşılamazsa ya da ayarlar yanlışsa bu çağrı hiç dönmeyebiliyor.
      await messaging.register().timeout(registrationTimeout);

      // Firebase kimliği yeniden bildirmeyebilir; önceki açılıştan bilinen kayıt tazelenir.
      final known = ref.read(preferencesProvider).getString(_installationKey);
      if (known != null && state.phase != PushPhase.ready) {
        await _registerDevice(known);
      }
      _watchForSilence();
    } on ApiException catch (error) {
      state = PushState(PushPhase.failed, error: error.message);
    } on TimeoutException {
      _reportSilence();
    } on StateError catch (error) {
      state = PushState(PushPhase.failed, error: error.message);
    } on PlatformException catch (error) {
      state = PushState(PushPhase.failed, error: error.message ?? error.code);
    } on Exception catch (error) {
      state = PushState(PushPhase.failed, error: '$error');
    } finally {
      _running = false;
    }
  }

  /// Firebase kimliği hiç bildirmezse (ör. Google Play Hizmetleri olmayan telefon) ekran
  /// sonsuza dek "Hazırlanıyor" demesin.
  void _watchForSilence() {
    if (state.phase != PushPhase.starting) {
      return;
    }
    _silenceTimer?.cancel();
    _silenceTimer = Timer(registrationTimeout, () {
      if (state.phase == PushPhase.starting) {
        _reportSilence();
      }
    });
  }

  void _reportSilence() => state = const PushState(
    PushPhase.failed,
    error: 'Firebase yanıt vermedi. Sunucudaki Firebase ayarlarını ve Google Play Hizmetleri\'ni kontrol et.',
  );

  /// Çıkışta telefonun kaydını siler. Sunucuda kayıt kalmadıysa `true`.
  Future<bool> unregister(ApiClient client) async {
    _silenceTimer?.cancel();
    final preferences = ref.read(preferencesProvider);
    final deviceId = preferences.getString(_deviceKey);
    var cleaned = true;

    if (deviceId != null) {
      try {
        await client.deleteDevice(deviceId);
      } on ApiException catch (error) {
        // 404: kayıt panelden zaten silinmiş.
        cleaned = error.status == 404;
      }
      try {
        await ref.read(pushMessagingProvider).unregister().timeout(const Duration(seconds: 10));
      } on Exception {
        // Firebase kaydı silinemese de sunucu kaydı silindi; bu telefona gönderim olmaz.
      }
    }

    await preferences.remove(_deviceKey);
    await preferences.remove(_installationKey);
    await preferences.remove(_configKey);
    state = const PushState(PushPhase.starting);
    return cleaned;
  }

  /// Kayıtlı ayar varsa beklemeden kullanılır: bildirime dokunarak açılan uygulama, görevi
  /// göstermek için önce ağı beklememeli. Değişiklik bir sonraki açılışta geçerli olur.
  Future<PushConfig> _loadConfig() async {
    final saved = ref.read(preferencesProvider).getString(_configKey);
    if (saved == null) {
      return _fetchConfig();
    }

    final config = PushConfig.fromJson(jsonDecode(saved) as Json);
    if (!config.isUsable) {
      return _fetchConfig();
    }

    unawaited(_fetchConfig().then((_) {}, onError: (Object _) {}));
    return config;
  }

  Future<PushConfig> _fetchConfig() async {
    final preferences = ref.read(preferencesProvider);

    try {
      final config = await ref.read(apiProvider).pushConfig();
      if (ref.read(sessionProvider) != null) {
        await preferences.setString(_configKey, jsonEncode(config.toJson()));
      }
      return config;
    } on ApiException catch (error) {
      // Cihaz uç noktası olmayan eski sunucu.
      if (error.status == 404) {
        return const PushConfig(enabled: false);
      }
      rethrow;
    }
  }

  Future<void> _registerDevice(String installationId) async {
    final preferences = ref.read(preferencesProvider);
    final api = ref.read(apiProvider);
    final previous = preferences.getString(_deviceKey);

    final id = await api.registerDevice(installationId: installationId, name: ref.read(deviceNameProvider));
    await preferences.setString(_deviceKey, id);
    await preferences.setString(_installationKey, installationId);
    state = PushState(PushPhase.ready, deviceId: id);

    if (previous != null && previous != id) {
      try {
        await api.deleteDevice(previous);
      } on ApiException {
        // Eski kimlik artık geçersiz; sunucu ilk gönderimde kaydı kendisi kapatır.
      }
    }
  }

  Future<void> _registered(String installationId) async {
    if (ref.read(sessionProvider) == null) {
      return;
    }
    try {
      await _registerDevice(installationId);
    } on ApiException catch (error) {
      state = PushState(PushPhase.failed, error: error.message);
    }
  }
}
