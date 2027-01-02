import 'dart:async';
import 'dart:convert';

import 'package:atn_mobile/data/api_client.dart';
import 'package:atn_mobile/data/models.dart';
import 'package:atn_mobile/data/session.dart';
import 'package:atn_mobile/push/push_controller.dart';
import 'package:atn_mobile/push/push_messaging.dart';
import 'package:atn_mobile/state/session_controller.dart';
import 'package:dio/dio.dart';
import 'package:flutter/foundation.dart';
import 'package:flutter_riverpod/misc.dart' show Override;
import 'package:shared_preferences/shared_preferences.dart';
import 'package:shared_preferences_platform_interface/in_memory_shared_preferences_async.dart';
import 'package:shared_preferences_platform_interface/shared_preferences_async_platform_interface.dart';

class RecordedRequest {
  RecordedRequest(this.method, this.uri, this.headers, this.body);

  final String method;
  final Uri uri;
  final Map<String, dynamic> headers;
  final Object? body;

  String get key => '$method ${uri.path}';
}

/// Sunucunun yerine geçer: yanıtlar `'GET /api/tasks'` gibi anahtarlarla verilir.
class FakeServer implements HttpClientAdapter {
  final requests = <RecordedRequest>[];
  final handlers = <String, ResponseBody Function(RecordedRequest request)>{};

  /// `true` iken hiçbir istek sunucuya ulaşmaz.
  bool offline = false;

  Iterable<String> get calls => requests.map((request) => request.key);

  void json(String key, Object? body, {int status = 200, Map<String, List<String>> headers = const {}}) =>
      handlers[key] = (_) => reply(body, status: status, headers: headers);

  static ResponseBody reply(Object? body, {int status = 200, Map<String, List<String>> headers = const {}}) =>
      ResponseBody.fromString(
        body == null ? '' : jsonEncode(body),
        status,
        headers: {
          if (body != null) Headers.contentTypeHeader: [Headers.jsonContentType],
          ...headers,
        },
      );

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async {
    final request = RecordedRequest(options.method, options.uri, options.headers, options.data);
    requests.add(request);

    if (offline) {
      throw DioException.connectionError(requestOptions: options, reason: 'kapalı');
    }
    // Canlı akış testlerde açık kalır ama veri göndermez.
    if (request.key == 'GET /api/tasks/stream' && !handlers.containsKey(request.key)) {
      return ResponseBody(const Stream.empty(), 503);
    }
    return handlers[request.key]?.call(request) ?? reply({'title': 'Yok: ${request.key}'}, status: 404);
  }

  @override
  void close({bool force = false}) {}
}

class MemorySessionStore implements SessionStore {
  Session? saved;

  @override
  Future<void> clear() async => saved = null;

  @override
  Future<Session?> read() async => saved;

  @override
  Future<void> write(Session session) async => saved = session;
}

class FakePushMessaging implements PushMessaging {
  bool permission = true;

  /// `null` iken Firebase kimlik bildirmez.
  String? installationId = 'kurulum-1';
  PushConfig? config;
  bool hangs = false;
  bool unregistered = false;
  int cleared = 0;
  final cancelledTags = <String>[];
  late void Function(String) onOpenTask;
  late void Function(String) onRegistered;

  @override
  Future<void> initialize(
    PushConfig config, {
    required void Function(String taskRunId) onOpenTask,
    required void Function(String installationId) onRegistered,
  }) async {
    this.config = config;
    this.onOpenTask = onOpenTask;
    this.onRegistered = onRegistered;
  }

  @override
  Future<bool> requestPermission() async => permission;

  @override
  Future<void> register() async {
    if (hangs) {
      return Completer<void>().future;
    }
    final id = installationId;
    if (id != null) {
      onRegistered(id);
    }
  }

  @override
  Future<void> cancelNotification(String tag) async => cancelledTags.add(tag);

  @override
  Future<void> clearNotifications() async => cleared++;

  @override
  Future<void> unregister() async => unregistered = true;
}

final testSession = Session(server: Uri.parse('https://atn.test'), apiKey: 'atn_test', ownsKey: true);

const pushConfigJson = {'enabled': true, 'projectId': 'p', 'appId': 'a', 'apiKey': 'k', 'senderId': 's'};

Future<List<Override>> testOverrides({
  required FakeServer fake,
  Session? session,
  MemorySessionStore? store,
  FakePushMessaging? push,
}) async {
  SharedPreferencesAsyncPlatform.instance = InMemorySharedPreferencesAsync.empty();
  final preferences = await SharedPreferencesWithCache.create(cacheOptions: const SharedPreferencesWithCacheOptions());

  return [
    preferencesProvider.overrideWithValue(preferences),
    initialSessionProvider.overrideWithValue(session),
    sessionStoreProvider.overrideWithValue(store ?? MemorySessionStore()),
    pushMessagingProvider.overrideWithValue(push ?? FakePushMessaging()),
    deviceNameProvider.overrideWithValue('Pixel 7'),
    apiClientFactoryProvider.overrideWithValue(
      ({required Uri server, String? apiKey, void Function()? onUnauthorized}) =>
          ApiClient(server: server, apiKey: apiKey, onUnauthorized: onUnauthorized, adapter: fake),
    ),
  ];
}

Json taskJson(
  String id, {
  String title = 'Görev',
  String status = 'Succeeded',
  DateTime? startedAt,
  Duration duration = const Duration(minutes: 4),
  Json extra = const {},
}) {
  final start = startedAt ?? DateTime.now().subtract(const Duration(minutes: 30));
  final isTerminal = {'Succeeded', 'Failed', 'Cancelled', 'TimedOut'}.contains(status);
  return {
    'id': id,
    'title': title,
    'status': status,
    'startedAt': start.toUtc().toIso8601String(),
    'completedAt': isTerminal ? start.add(duration).toUtc().toIso8601String() : null,
    'durationMs': isTerminal ? duration.inMilliseconds : null,
    'isTerminal': isTerminal,
    'interruptedByUser': false,
    ...extra,
  };
}

Json statsJson({int active = 0, int waiting = 0, List<Json> tasks = const []}) => {
  'activeCount': active,
  'waitingCount': waiting,
  'todayCount': tasks.length,
  'successRate': 0.75,
  'tokenUsage': {
    'today': {'totalTokens': 12400},
  },
  'recentTasks': tasks,
};

Json pageJson(List<Json> items, {int page = 1, bool hasNext = false}) => {
  'items': items,
  'page': page,
  'hasNextPage': hasNext,
};
