import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../push/push_controller.dart';
import '../../state/live_controller.dart';
import 'dashboard_screen.dart';
import 'notifications_screen.dart';
import 'settings_screen.dart';
import 'tasks_screen.dart';

/// Alt gezinme çubuğu ve uygulamanın ön plan yaşam döngüsü.
class HomeShell extends ConsumerStatefulWidget {
  const HomeShell({super.key});

  @override
  ConsumerState<HomeShell> createState() => _HomeShellState();
}

class _HomeShellState extends ConsumerState<HomeShell> {
  late final AppLifecycleListener _lifecycle;
  late final LiveController _live = ref.read(liveProvider.notifier);
  int _index = 0;

  @override
  void initState() {
    super.initState();
    _lifecycle = AppLifecycleListener(onResume: _resume, onHide: _live.pause);
    // Sağlayıcılar ilk çizim sürerken değiştirilemez.
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (mounted) {
        _resume();
      }
    });
  }

  @override
  void dispose() {
    _lifecycle.dispose();
    // Oturum kapandı; ağaç çözülürken sağlayıcı değiştirilemediği için sonraya bırakılır.
    unawaited(Future.microtask(_live.pause));
    super.dispose();
  }

  void _resume() {
    _live.resume();
    unawaited(ref.read(pushProvider.notifier).start());
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    body: SafeArea(
      bottom: false,
      child: switch (_index) {
        0 => const DashboardScreen(),
        1 => const TasksScreen(),
        2 => const NotificationsScreen(),
        _ => const SettingsScreen(),
      },
    ),
    bottomNavigationBar: NavigationBar(
      selectedIndex: _index,
      onDestinationSelected: (index) => setState(() => _index = index),
      destinations: const [
        NavigationDestination(icon: Icon(Icons.timeline), label: 'Özet'),
        NavigationDestination(icon: Icon(Icons.checklist), label: 'Görevler'),
        NavigationDestination(icon: Icon(Icons.notifications_none), label: 'Bildirimler'),
        NavigationDestination(icon: Icon(Icons.tune), label: 'Ayarlar'),
      ],
    ),
  );
}
