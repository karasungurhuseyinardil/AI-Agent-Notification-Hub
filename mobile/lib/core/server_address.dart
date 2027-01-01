/// Kullanıcının yazdığı sunucu adresini kullanılabilir bir kök adrese çevirir.
///
/// Şema yazılmamışsa yerel ağ adresleri `http`, diğerleri `https` sayılır. Parola ve anahtar
/// bu adrese gideceği için internetteki bir sunucuya şifresiz bağlanmaya izin verilmez.
Uri parseServerAddress(String input) {
  final text = input.trim();
  if (text.isEmpty) {
    throw const FormatException('Sunucu adresini yazın.');
  }

  final hasScheme = text.contains('://');
  final candidate = Uri.tryParse(hasScheme ? text : 'https://$text');

  if (candidate == null ||
      candidate.host.isEmpty ||
      candidate.host.contains('%') ||
      !{'http', 'https'}.contains(candidate.scheme)) {
    throw const FormatException('Bu bir sunucu adresine benzemiyor.');
  }

  final isLocal = isLocalNetworkHost(candidate.host);
  final scheme = hasScheme ? candidate.scheme : (isLocal ? 'http' : 'https');

  if (scheme == 'http' && !isLocal) {
    throw const FormatException('İnternetteki sunucuya şifresiz bağlanılmaz. https:// kullanın.');
  }

  return Uri(scheme: scheme, host: candidate.host, port: candidate.hasPort ? candidate.port : null);
}

/// Adres yalnızca yerel ağda (ya da Tailscale gibi özel bir ağda) mı anlamlı?
bool isLocalNetworkHost(String host) {
  final parts = host.split('.').map(int.tryParse).toList();

  if (parts.length == 4 && parts.every((part) => part != null && part >= 0 && part <= 255)) {
    final a = parts[0]!;
    final b = parts[1]!;

    return a == 10 ||
        a == 127 ||
        (a == 192 && b == 168) ||
        (a == 172 && b >= 16 && b <= 31) ||
        (a == 169 && b == 254) ||
        (a == 100 && b >= 64 && b <= 127);
  }

  if (host.contains(':')) {
    final lower = host.toLowerCase();
    return lower == '::1' || lower.startsWith('fe80:') || lower.startsWith('fc') || lower.startsWith('fd');
  }

  return !host.contains('.') || host.endsWith('.local') || host.endsWith('.lan');
}
