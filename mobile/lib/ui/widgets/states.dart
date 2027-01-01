import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_riverpod/misc.dart' show ProviderException;

import '../../core/theme.dart';
import '../../data/api_client.dart';

/// Hata nesnesinden kullanıcıya gösterilecek cümle.
String messageOf(Object error) {
  // Riverpod, başka bir sağlayıcıdan gelen hatayı kendi türüyle sarar.
  final cause = error is ProviderException ? error.exception : error;
  return switch (cause) {
    ApiException(:final message) => message,
    FormatException(:final message) => message,
    _ => 'Beklenmedik bir hata oluştu.',
  };
}

/// Veri geldikten sonra arka plandaki tazelemeler ekranı boşaltmaz; ilk yükleme ve ilk hata
/// için ayrı görünüm çizer.
class AsyncBody<T> extends StatelessWidget {
  const AsyncBody({required this.value, required this.onRetry, required this.builder, super.key});

  final AsyncValue<T> value;
  final VoidCallback onRetry;
  final Widget Function(T data) builder;

  @override
  Widget build(BuildContext context) {
    final data = value.value;
    if (data != null) {
      return builder(data);
    }
    if (value.hasError && !value.isLoading) {
      return MessageView(
        icon: Icons.cloud_off_outlined,
        title: messageOf(value.error!),
        action: OutlinedButton(onPressed: onRetry, child: const Text('Yeniden dene')),
      );
    }
    return const Center(child: CircularProgressIndicator());
  }
}

/// Ortada duran kısa mesaj: boş liste, hata.
class MessageView extends StatelessWidget {
  const MessageView({required this.icon, required this.title, super.key, this.detail, this.action});

  final IconData icon;
  final String title;
  final String? detail;
  final Widget? action;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;

    return Center(
      child: Padding(
        padding: const EdgeInsets.all(Gap.xxl),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Icon(icon, size: 36, color: AtnColors.textMuted),
            const SizedBox(height: Gap.lg),
            Text(title, style: text.titleMedium, textAlign: TextAlign.center),
            if (detail != null) ...[
              const SizedBox(height: Gap.sm),
              Text(
                detail!,
                style: text.bodyMedium?.copyWith(color: AtnColors.textMuted),
                textAlign: TextAlign.center,
              ),
            ],
            if (action != null) ...[const SizedBox(height: Gap.xl), action!],
          ],
        ),
      ),
    );
  }
}

/// Sunucuya ulaşılamadığında eski verinin üstünde duran uyarı.
class OfflineNotice extends StatelessWidget {
  const OfflineNotice(this.label, {super.key});

  final String label;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.fromLTRB(Gap.lg, Gap.sm, Gap.lg, Gap.sm),
    child: Row(
      children: [
        const Icon(Icons.cloud_off_outlined, size: 18, color: AtnColors.waiting),
        const SizedBox(width: Gap.sm),
        Expanded(child: Text(label, style: Theme.of(context).textTheme.bodySmall)),
      ],
    ),
  );
}

/// Liste ve bölüm başlığı.
class SectionHeader extends StatelessWidget {
  const SectionHeader(this.title, {super.key});

  final String title;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.fromLTRB(Gap.lg, Gap.xl, Gap.lg, Gap.xs),
    child: Text(title, style: Theme.of(context).textTheme.titleSmall?.copyWith(color: AtnColors.textMuted)),
  );
}
