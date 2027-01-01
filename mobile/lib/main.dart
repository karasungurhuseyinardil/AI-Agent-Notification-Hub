import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/date_symbol_data_local.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'app.dart';
import 'data/session.dart';
import 'push/push_controller.dart';
import 'state/session_controller.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  await initializeDateFormatting('tr');

  const store = SecureSessionStore();
  final (preferences, session, deviceName) = await (
    SharedPreferencesWithCache.create(cacheOptions: const SharedPreferencesWithCacheOptions()),
    store.read(),
    _readDeviceName(),
  ).wait;

  runApp(
    ProviderScope(
      // Otomatik yeniden deneme kapalı: hata ekranı "Yeniden dene" sunuyor, canlı akış da
      // bağlantı dönünce ekranları kendisi tazeliyor.
      retry: (_, _) => null,
      overrides: [
        preferencesProvider.overrideWithValue(preferences),
        sessionStoreProvider.overrideWithValue(store),
        initialSessionProvider.overrideWithValue(session),
        deviceNameProvider.overrideWithValue(deviceName),
        openTaskProvider.overrideWithValue(openTaskFromNotification),
      ],
      child: const AtnApp(),
    ),
  );
}

Future<String> _readDeviceName() async {
  try {
    return await const MethodChannel('atn/device').invokeMethod<String>('name') ?? 'Android';
  } on PlatformException {
    return 'Android';
  } on MissingPluginException {
    return 'Android';
  }
}
