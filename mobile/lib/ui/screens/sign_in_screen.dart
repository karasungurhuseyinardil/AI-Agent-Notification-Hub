import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/theme.dart';
import '../../state/session_controller.dart';
import '../widgets/states.dart';

enum _Method { password, apiKey }

class SignInScreen extends ConsumerStatefulWidget {
  const SignInScreen({super.key});

  @override
  ConsumerState<SignInScreen> createState() => _SignInScreenState();
}

class _SignInScreenState extends ConsumerState<SignInScreen> {
  final _server = TextEditingController();
  final _email = TextEditingController();
  final _password = TextEditingController();
  final _apiKey = TextEditingController();

  _Method _method = _Method.password;
  bool _busy = false;
  String? _error;

  @override
  void dispose() {
    for (final controller in [_server, _email, _password, _apiKey]) {
      controller.dispose();
    }
    super.dispose();
  }

  Future<void> _submit() async {
    final missing = switch (_method) {
      _Method.password when _email.text.trim().isEmpty || _password.text.isEmpty => 'E-posta ve parolayı yazın.',
      _Method.apiKey when _apiKey.text.trim().isEmpty => 'API anahtarını yapıştırın.',
      _ => null,
    };
    if (missing != null) {
      setState(() => _error = missing);
      return;
    }

    setState(() {
      _busy = true;
      _error = null;
    });

    final session = ref.read(sessionProvider.notifier);
    try {
      switch (_method) {
        case _Method.password:
          await session.signInWithPassword(server: _server.text, email: _email.text, password: _password.text);
          TextInput.finishAutofillContext();
        case _Method.apiKey:
          await session.signInWithKey(server: _server.text, apiKey: _apiKey.text);
      }
    } on Exception catch (error) {
      if (mounted) {
        setState(() => _error = messageOf(error));
      }
    } finally {
      if (mounted) {
        setState(() => _busy = false);
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final message = _error ?? ref.watch(signInNoticeProvider);

    return Scaffold(
      body: SafeArea(
        child: AutofillGroup(
          child: ListView(
            padding: const EdgeInsets.fromLTRB(Gap.xl, 56, Gap.xl, Gap.xl),
            children: [
              Align(
                alignment: Alignment.centerLeft,
                child: Image.asset('assets/bell.png', width: 64, height: 64, excludeFromSemantics: true),
              ),
              const SizedBox(height: Gap.xl),
              Text('Agent işini bitirince haberin olsun', style: text.headlineMedium),
              const SizedBox(height: Gap.sm),
              Text(
                'Kendi AI Task Notifier sunucuna bağlan.',
                style: text.bodyLarge?.copyWith(color: AtnColors.textMuted),
              ),
              const SizedBox(height: Gap.xxl),
              TextField(
                controller: _server,
                keyboardType: TextInputType.url,
                autocorrect: false,
                textInputAction: TextInputAction.next,
                decoration: const InputDecoration(labelText: 'Sunucu adresi', hintText: 'atn.ornek.com'),
              ),
              const SizedBox(height: Gap.lg),
              SegmentedButton(
                segments: const [
                  ButtonSegment(value: _Method.password, label: Text('E-posta')),
                  ButtonSegment(value: _Method.apiKey, label: Text('API anahtarı')),
                ],
                selected: {_method},
                showSelectedIcon: false,
                onSelectionChanged: (selection) => setState(() {
                  _method = selection.first;
                  _error = null;
                }),
              ),
              const SizedBox(height: Gap.lg),
              if (_method == _Method.password) ...[
                TextField(
                  controller: _email,
                  keyboardType: TextInputType.emailAddress,
                  autofillHints: const [AutofillHints.username],
                  autocorrect: false,
                  textInputAction: TextInputAction.next,
                  decoration: const InputDecoration(labelText: 'E-posta'),
                ),
                const SizedBox(height: Gap.md),
                TextField(
                  controller: _password,
                  obscureText: true,
                  autofillHints: const [AutofillHints.password],
                  onSubmitted: (_) => _submit(),
                  decoration: const InputDecoration(labelText: 'Parola'),
                ),
              ] else
                TextField(
                  controller: _apiKey,
                  obscureText: true,
                  autocorrect: false,
                  enableSuggestions: false,
                  onSubmitted: (_) => _submit(),
                  decoration: const InputDecoration(labelText: 'API anahtarı', hintText: 'atn_…'),
                ),
              if (message != null) ...[
                const SizedBox(height: Gap.md),
                Semantics(
                  liveRegion: true,
                  child: Text(message, style: text.bodyMedium?.copyWith(color: AtnColors.failed)),
                ),
              ],
              const SizedBox(height: Gap.xl),
              FilledButton(
                onPressed: _busy ? null : _submit,
                child: _busy
                    ? const SizedBox.square(dimension: 20, child: CircularProgressIndicator(strokeWidth: 2))
                    : const Text('Bağlan'),
              ),
              if (_method == _Method.password) ...[
                const SizedBox(height: Gap.md),
                Text(
                  'Parolan telefonda saklanmaz; yerine bu telefona özel, panelden iptal edilebilen bir anahtar alınır.',
                  style: text.bodySmall?.copyWith(color: AtnColors.textMuted),
                ),
              ],
            ],
          ),
        ),
      ),
    );
  }
}
