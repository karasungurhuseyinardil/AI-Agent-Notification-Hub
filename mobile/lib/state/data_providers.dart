import 'dart:async';

import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../data/api_client.dart';
import '../data/models.dart';
import '../push/push_controller.dart';
import 'live_controller.dart';
import 'session_controller.dart';

/// Ekrana verilen veri ve nereden geldiği.
class Loaded<T> {
  const Loaded(this.value, {required this.at, this.offline = false});

  final T value;
  final DateTime at;

  /// Sunucuya ulaşılamadı, son kayıt gösteriliyor.
  final bool offline;
}

Future<Loaded<Json>> _fetchOrCached(Ref ref, String? cacheKey, Future<Json> Function() fetch) async {
  final cache = ref.read(cacheProvider);

  try {
    final json = await fetch();
    if (cacheKey != null) {
      await cache.write(cacheKey, json);
    }
    return Loaded(json, at: DateTime.now());
  } on ApiException catch (error) {
    final serverIsDown = error.isOffline || error.status! >= 500;
    final cached = serverIsDown && cacheKey != null ? cache.read(cacheKey) : null;
    if (cached == null) {
      rethrow;
    }
    return Loaded(cached.$1, at: cached.$2, offline: true);
  }
}

final dashboardProvider = FutureProvider.autoDispose<Loaded<DashboardStats>>((ref) async {
  ref.watch(liveProvider.select((live) => live.revision));
  final result = await _fetchOrCached(ref, 'dashboard', ref.watch(apiProvider).dashboardJson);
  return Loaded(DashboardStats.fromJson(result.value), at: result.at, offline: result.offline);
});

final taskProvider = FutureProvider.autoDispose.family<TaskDetail, String>((ref, id) {
  ref.watch(liveProvider.select((live) => live.revision));
  return ref.watch(apiProvider).task(id);
});

final taskLogsProvider = FutureProvider.autoDispose.family<List<TaskLog>, String>((ref, id) {
  ref.watch(liveProvider.select((live) => live.revision));
  return ref.watch(apiProvider).taskLogs(id);
});

enum TaskFilter {
  all('Hepsi'),
  active('Sürüyor'),
  waiting('Seni bekliyor'),
  failed('Hatalı'),
  succeeded('Biten');

  const TaskFilter(this.label);

  final String label;

  TaskStatus? get status => switch (this) {
    waiting => TaskStatus.waiting,
    failed => TaskStatus.failed,
    succeeded => TaskStatus.succeeded,
    _ => null,
  };
}

typedef TaskQuery = ({TaskFilter filter, String search});

class PagedState<T> {
  const PagedState({
    required this.items,
    required this.page,
    required this.hasNext,
    this.offline = false,
    this.loadMoreFailed = false,
  });

  final List<T> items;
  final int page;
  final bool hasNext;
  final bool offline;

  /// Sonraki sayfa gelmedi; liste yerinde kalır, altta yeniden deneme çıkar.
  final bool loadMoreFailed;
}

abstract class PagedController<T> extends AsyncNotifier<PagedState<T>> {
  bool _loadingMore = false;

  /// Son yüklemeden sonra kayıt silindi; sunucudaki sayfalar bir kayıt yukarı kaydı.
  bool _shifted = false;

  String? get cacheKey;
  Future<Json> fetch(int page);
  T parse(Json json);
  String idOf(T item);

  @override
  Future<PagedState<T>> build() {
    ref.watch(apiProvider);
    ref.listen(liveProvider.select((live) => live.revision), (_, _) => refresh());
    return _firstPage();
  }

  Future<PagedState<T>> _firstPage() async {
    final result = await _fetchOrCached(ref, cacheKey, () => fetch(1));
    final paged = Paged.fromJson(result.value, parse);
    return PagedState(items: paged.items, page: 1, hasNext: paged.hasNext && !result.offline, offline: result.offline);
  }

  /// Listeyi kaydırma konumunu bozmadan tazeler.
  ///
  /// Birden fazla sayfa açıksa yalnızca ilk sayfa yenilenir ve kalanın üstüne işlenir;
  /// tek sayfaya dönmek kullanıcıyı listenin başına fırlatırdı.
  Future<void> refresh() async {
    final next = await AsyncValue.guard(_firstPage);
    if (!ref.mounted) {
      return;
    }

    final current = state.value;
    if (next.hasError && current != null) {
      return;
    }

    final fresh = next.value;
    if (fresh == null || current == null || current.page == 1 || fresh.offline) {
      state = next;
      return;
    }

    final freshIds = fresh.items.map(idOf).toSet();
    state = AsyncData(
      PagedState(
        items: [...fresh.items, ...current.items.where((item) => !freshIds.contains(idOf(item)))],
        page: current.page,
        hasNext: current.hasNext,
      ),
    );
  }

  Future<void> loadMore() async {
    final current = state.value;
    if (current == null || !current.hasNext || _loadingMore) {
      return;
    }

    _loadingMore = true;
    // Kayma varsa aynı sayfa yeniden istenir; yoksa araya düşen kayıt hiç görünmezdi.
    final page = _shifted ? current.page : current.page + 1;
    _shifted = false;
    try {
      final next = Paged.fromJson(await fetch(page), parse);
      if (!ref.mounted) {
        return;
      }
      // İstek sürerken canlı tazeleme listeyi değiştirmiş olabilir; son hâline eklenir.
      final latest = state.value ?? current;
      final known = latest.items.map(idOf).toSet();
      state = AsyncData(
        PagedState(
          items: [...latest.items, ...next.items.where((item) => !known.contains(idOf(item)))],
          page: next.page,
          hasNext: next.hasNext,
        ),
      );
    } on ApiException {
      if (ref.mounted) {
        final latest = state.value ?? current;
        state = AsyncData(
          PagedState(items: latest.items, page: latest.page, hasNext: latest.hasNext, loadMoreFailed: true),
        );
      }
    } finally {
      _loadingMore = false;
    }
  }

  /// Kaydı listeden hemen kaldırır; sunucu silmezse geri koyar.
  Future<void> remove(T item, Future<void> Function() delete) async {
    final index = state.value?.items.indexWhere((other) => idOf(other) == idOf(item)) ?? -1;
    if (index < 0) {
      return;
    }
    _setItems((items) => items.where((other) => idOf(other) != idOf(item)).toList());

    try {
      await delete();
      _shifted = true;
    } on ApiException catch (error) {
      // 404: kayıt başka yerden zaten silinmiş.
      if (error.status == 404) {
        _shifted = true;
        return;
      }
      if (ref.mounted) {
        _setItems(
          (items) => items.any((other) => idOf(other) == idOf(item))
              ? items
              : ([...items]..insert(index.clamp(0, items.length), item)),
        );
      }
      rethrow;
    }
  }

  void _setItems(List<T> Function(List<T> items) change) {
    final current = state.value;
    if (current == null) {
      return;
    }
    state = AsyncData(
      PagedState(
        items: change(current.items),
        page: current.page,
        hasNext: current.hasNext,
        offline: current.offline,
        loadMoreFailed: current.loadMoreFailed,
      ),
    );
  }
}

final tasksProvider = AsyncNotifierProvider.autoDispose.family<TasksController, PagedState<TaskSummary>, TaskQuery>(
  TasksController.new,
);

class TasksController extends PagedController<TaskSummary> {
  TasksController(this.query);

  final TaskQuery query;

  @override
  String? get cacheKey => query == (filter: TaskFilter.all, search: '') ? 'tasks' : null;

  @override
  Future<Json> fetch(int page) => ref
      .read(apiProvider)
      .tasksJson(
        search: query.search,
        status: query.filter.status,
        onlyActive: query.filter == TaskFilter.active,
        page: page,
      );

  @override
  TaskSummary parse(Json json) => TaskSummary.fromJson(json);

  @override
  String idOf(TaskSummary item) => item.id;
}

final notificationsProvider = AsyncNotifierProvider.autoDispose<NotificationsController, PagedState<NotificationItem>>(
  NotificationsController.new,
);

class NotificationsController extends PagedController<NotificationItem> {
  @override
  String get cacheKey => 'notifications';

  @override
  Future<Json> fetch(int page) => ref.read(apiProvider).notificationsJson(page: page);

  @override
  NotificationItem parse(Json json) => NotificationItem.fromJson(json);

  @override
  String idOf(NotificationItem item) => item.id;

  Future<void> delete(NotificationItem item) async {
    await remove(item, () => ref.read(apiProvider).deleteNotification(item.id));
    final tag = (item.taskRunId?.isNotEmpty ?? false) ? item.taskRunId! : item.id;
    unawaited(ref.read(pushMessagingProvider).cancelNotification(tag));
  }
}
