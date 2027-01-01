import 'dart:convert';

import 'package:flutter/services.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';

/// Telefonun sunucuya nasıl bağlandığı.
class Session {
  const Session({required this.server, required this.apiKey, required this.ownsKey, this.account});

  factory Session.fromJson(Map<String, dynamic> json) => Session(
    server: Uri.parse(json['server'] as String),
    apiKey: json['apiKey'] as String,
    ownsKey: json['ownsKey'] as bool,
    account: json['account'] as String?,
  );

  final Uri server;
  final String apiKey;

  /// Anahtarı uygulama mı üretti? Elle yapıştırılan anahtarı bir agent da kullanıyor
  /// olabilir; çıkışta yalnızca uygulamanın kendi anahtarı iptal edilir.
  final bool ownsKey;

  /// Girişte kullanılan e-posta; anahtarla girildiyse `null`.
  final String? account;

  Map<String, dynamic> toJson() => {
    'server': server.toString(),
    'apiKey': apiKey,
    'ownsKey': ownsKey,
    'account': account,
  };
}

/// Oturumun saklandığı yer.
abstract interface class SessionStore {
  Future<Session?> read();
  Future<void> write(Session session);
  Future<void> clear();
}

/// Anahtarı Android Keystore ile şifreli saklar.
class SecureSessionStore implements SessionStore {
  const SecureSessionStore([this._storage = const FlutterSecureStorage()]);

  static const _key = 'session';

  final FlutterSecureStorage _storage;

  @override
  Future<Session?> read() async {
    try {
      final text = await _storage.read(key: _key);
      return text == null ? null : Session.fromJson(jsonDecode(text) as Map<String, dynamic>);
    } on PlatformException {
      // Keystore anahtarı kaybolmuş (ör. yedekten dönülen telefon): kayıt çözülemez, giriş istenir.
      return null;
    } on FormatException {
      return null;
    }
  }

  @override
  Future<void> write(Session session) => _storage.write(key: _key, value: jsonEncode(session.toJson()));

  @override
  Future<void> clear() => _storage.delete(key: _key);
}
