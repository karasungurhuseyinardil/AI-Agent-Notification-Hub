import 'dart:async';
import 'dart:math';

import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../data/api_client.dart';
import 'session_controller.dart';

class LiveState {
  const LiveState({this.connected = false, this.revision = 0});

  final bool connected;

  /// Her değişiklikte artar; ekranlar bunu izleyerek kendini tazeler.
  final int revision;
}

final liveProvider = NotifierProvider<LiveController, LiveState>(LiveController.new);

/// Uygulama ön plandayken canlı akışı açık tutar.
///
/// Arka planda akış kapatılır: telefonu uyanık tutmak yerine bildirim bekleriz.
class LiveController extends Notifier<LiveState> {
  static const _debounce = Duration(milliseconds: 400);

  CancelToken? _cancel;
  Timer? _bumpTimer;

  @override
  LiveState build() {
    ref.onDispose(() {
      _cancel?.cancel();
      _bumpTimer?.cancel();
    });
    return const LiveState();
  }

  /// Akışı başlatır ve arka plandayken kaçırılanlar için ekranları tazeler.
  void resume() {
    if (_cancel != null) {
      return;
    }
    final cancel = _cancel = CancelToken();
    _bump();
    unawaited(_run(cancel));
  }

  void pause() {
    _cancel?.cancel();
    _cancel = null;
    state = LiveState(revision: state.revision);
  }

  Future<void> _run(CancelToken cancel) async {
    var failures = 0;

    while (ref.mounted && !cancel.isCancelled) {
      final startedAt = DateTime.now();

      try {
        await for (final _ in ref.read(apiProvider).taskEvents(cancelToken: cancel, onOpen: _opened)) {
          _scheduleBump();
        }
      } on ApiException catch (error) {
        if (error.status == 401) {
          return;
        }
      } on Object {
        // Akış ortasında kopma: türü ne olursa olsun yeniden bağlanılır.
      }

      if (!ref.mounted || cancel.isCancelled) {
        return;
      }

      state = LiveState(revision: state.revision);
      failures = DateTime.now().difference(startedAt) > const Duration(minutes: 1) ? 0 : failures + 1;
      await Future<void>.delayed(Duration(seconds: min(30, 1 << min(failures, 5))));
    }
  }

  void _opened() {
    if (ref.mounted) {
      // Bağlantı yokken değişenler akıştan gelmez; açılışta bir kez tazelenir.
      state = LiveState(connected: true, revision: state.revision + 1);
    }
  }

  void _scheduleBump() {
    _bumpTimer ??= Timer(_debounce, () {
      _bumpTimer = null;
      _bump();
    });
  }

  void _bump() {
    if (ref.mounted) {
      state = LiveState(connected: state.connected, revision: state.revision + 1);
    }
  }
}
