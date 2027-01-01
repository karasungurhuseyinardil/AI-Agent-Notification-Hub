import 'package:flutter/material.dart';
import 'package:flutter_localizations/flutter_localizations.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import 'core/theme.dart';
import 'state/session_controller.dart';
import 'ui/screens/home_shell.dart';
import 'ui/screens/sign_in_screen.dart';
import 'ui/screens/task_detail_screen.dart';

final _navigatorKey = GlobalKey<NavigatorState>();

/// Dokunulan bildirimin görevini açar. Uygulama yeni başlıyorsa ilk kare beklenir.
void openTaskFromNotification(String taskRunId) {
  WidgetsBinding.instance.addPostFrameCallback((_) {
    final navigator = _navigatorKey.currentState;
    if (navigator != null) {
      openTaskDetail(navigator, taskRunId);
    }
  });
  WidgetsBinding.instance.scheduleFrame();
}

class AtnApp extends ConsumerWidget {
  const AtnApp({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final isSignedIn = ref.watch(sessionProvider.select((session) => session != null));

    // Oturum bir ayrıntı ekranı açıkken düşebilir; altta kalan giriş ekranı görünmez olurdu.
    ref.listen(sessionProvider, (_, session) {
      if (session == null) {
        _navigatorKey.currentState?.popUntil((route) => route.isFirst);
      }
    });

    return MaterialApp(
      title: 'AI Task Notifier',
      debugShowCheckedModeBanner: false,
      navigatorKey: _navigatorKey,
      theme: buildAtnTheme(),
      locale: const Locale('tr'),
      supportedLocales: const [Locale('tr')],
      localizationsDelegates: GlobalMaterialLocalizations.delegates,
      home: isSignedIn ? const HomeShell() : const SignInScreen(),
    );
  }
}
