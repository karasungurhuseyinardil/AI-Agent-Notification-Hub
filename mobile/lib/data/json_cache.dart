import 'dart:convert';

import 'package:shared_preferences/shared_preferences.dart';

import 'models.dart';

/// Son başarılı yanıtları saklar; sunucuya ulaşılamadığında ekran boş kalmaz.
class JsonCache {
  const JsonCache(this._preferences);

  static const _prefix = 'cache.';

  final SharedPreferencesWithCache _preferences;

  (Json, DateTime)? read(String key) {
    final text = _preferences.getString('$_prefix$key');
    if (text == null) {
      return null;
    }
    final entry = jsonDecode(text) as Json;
    return (entry['data'] as Json, DateTime.parse(entry['at'] as String));
  }

  Future<void> write(String key, Json data) =>
      _preferences.setString('$_prefix$key', jsonEncode({'at': DateTime.now().toIso8601String(), 'data': data}));

  /// Oturum kapanınca önceki hesabın görevleri telefonda kalmasın.
  Future<void> clear() async {
    for (final key in _preferences.keys.where((key) => key.startsWith(_prefix)).toList()) {
      await _preferences.remove(key);
    }
  }
}
