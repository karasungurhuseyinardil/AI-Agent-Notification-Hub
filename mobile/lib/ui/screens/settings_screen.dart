import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/theme.dart';
import '../../push/push_controller.dart';
import '../../state/session_controller.dart';
import '../widgets/states.dart';

class SettingsScreen extends ConsumerStatefulWidget {
  const SettingsScreen({super.key});

  @override
  ConsumerState<SettingsScreen> createState() => _SettingsScreenState();
}

class _SettingsScreenState extends ConsumerState<SettingsScreen> {
  bool _testing = false;
  bool _signingOut = false;

  Future<void> _sendTest(String deviceId) async {
    final messenger = ScaffoldMessenger.of(context);
    setState(() => _testing = true);
    try {
      await ref.read(apiProvider).testDevice(deviceId);
      messenger.showSnackBar(const SnackBar(content: Text('Deneme bildirimi gönderildi.')));
    } on Exception catch (error) {
      messenger.showSnackBar(SnackBar(content: Text(messageOf(error))));
    } finally {
      if (mounted) {
        setState(() => _testing = false);
      }
    }
  }

  Future<void> _signOut() async {
    final messenger = ScaffoldMessenger.of(context);
    setState(() => _signingOut = true);

    final cleaned = await ref.read(sessionProvider.notifier).signOut();
    if (!cleaned) {
      messenger.showSnackBar(
        const SnackBar(
          duration: Duration(seconds: 8),
          content: Text(
            'Çıkış yapıldı ama sunucuya ulaşılamadı. '
            'Bu telefonun anahtarını ve kanalını panelden kaldırın.',
          ),
        ),
      );
    }
  }

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final muted = text.bodyMedium?.copyWith(color: AtnColors.textMuted);
    final session = ref.watch(sessionProvider);
    final push = ref.watch(pushProvider);
    final (pushTitle, pushDetail) = _describe(push);

    return ListView(
      padding: const EdgeInsets.fromLTRB(Gap.lg, Gap.xl, Gap.lg, Gap.xl),
      children: [
        Text('Ayarlar', style: text.titleLarge),
        const SizedBox(height: Gap.xl),
        Text('Anlık bildirim', style: text.titleSmall?.copyWith(color: AtnColors.textMuted)),
        const SizedBox(height: Gap.sm),
        Text(pushTitle, style: text.titleMedium),
        const SizedBox(height: Gap.xs),
        Text(pushDetail, style: muted),
        const SizedBox(height: Gap.md),
        if (push.phase == PushPhase.ready)
          OutlinedButton(
            onPressed: _testing ? null : () => _sendTest(push.deviceId!),
            child: const Text('Deneme bildirimi gönder'),
          )
        else if (push.phase != PushPhase.starting)
          OutlinedButton(onPressed: ref.read(pushProvider.notifier).start, child: const Text('Yeniden dene')),
        const SizedBox(height: Gap.xl),
        const Divider(),
        const SizedBox(height: Gap.xl),
        Text('Hesap', style: text.titleSmall?.copyWith(color: AtnColors.textMuted)),
        const SizedBox(height: Gap.sm),
        Text(session?.account ?? 'API anahtarıyla bağlı', style: text.titleMedium),
        const SizedBox(height: Gap.xs),
        Text('${session?.server ?? ''}', style: muted),
        const SizedBox(height: Gap.md),
        OutlinedButton(onPressed: _signingOut ? null : _signOut, child: const Text('Çıkış yap')),
        const SizedBox(height: Gap.sm),
        Text(
          session?.ownsKey ?? false
              ? 'Çıkışta bu telefonun anahtarı iptal edilir ve bildirim kaydı silinir.'
              : 'Çıkışta bildirim kaydı silinir. Anahtar başka yerde de kullanılabileceği için iptal edilmez.',
          style: text.bodySmall?.copyWith(color: AtnColors.textMuted),
        ),
      ],
    );
  }

  static (String, String) _describe(PushState push) => switch (push.phase) {
    PushPhase.starting => ('Hazırlanıyor', 'Telefon sunucuya kaydediliyor.'),
    PushPhase.ready => (
      'Açık',
      'Hangi görevlerin bildirim göndereceğini panelde Bildirim Kanalları ekranından seçersin.',
    ),
    PushPhase.notConfigured => (
      'Sunucuda kurulu değil',
      'Görevleri buradan izleyebilirsin ama telefona bildirim gelmez. Sunucuya Firebase ayarlarını eklemek gerekiyor.',
    ),
    PushPhase.denied => ('İzin verilmedi', 'Android ayarlarında bu uygulamanın bildirimlerini aç, sonra yeniden dene.'),
    PushPhase.failed => ('Kurulamadı', push.error ?? 'Bilinmeyen hata.'),
  };
}
