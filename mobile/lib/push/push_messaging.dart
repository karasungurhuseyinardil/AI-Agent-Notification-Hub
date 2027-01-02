import 'dart:async';

import 'package:firebase_core/firebase_core.dart';
import 'package:firebase_messaging/firebase_messaging.dart';
import 'package:flutter_local_notifications/flutter_local_notifications.dart';

import '../data/models.dart';

/// Bildirimin telefondaki tarafı. Testler Firebase olmadan bunun sahtesini kullanır.
abstract interface class PushMessaging {
  /// Birden fazla çağrılabilir; dinleyiciler bir kez bağlanır.
  Future<void> initialize(
    PushConfig config, {
    required void Function(String taskRunId) onOpenTask,
    required void Function(String installationId) onRegistered,
  });

  Future<bool> requestPermission();

  /// Telefonu Firebase'e kaydeder; kimlik `onRegistered` ile gelir ve sonradan değişebilir.
  Future<void> register();

  /// Çekmecedeki tek bir bildirimi etiketiyle kaldırır.
  Future<void> cancelNotification(String tag);

  /// Çekmecedeki bildirimleri kaldırır; simgedeki sayı da böylece sıfırlanır.
  Future<void> clearNotifications();

  /// Firebase kaydını siler; kendi sunucumuza ulaşılamasa da bildirim kesilir.
  Future<void> unregister();
}

/// Firebase, derleme sırasında değil sunucudan gelen ayarlarla başlatılır: herkes kendi
/// sunucusunu kurduğu için uygulamaya gömülecek tek bir Firebase projesi yok.
class FirebasePushMessaging implements PushMessaging {
  /// Kimlikler sunucudaki `FcmNotificationProvider` ile aynı olmalı.
  static const _tasks = AndroidNotificationChannel(
    'atn_tasks',
    'Görevler',
    description: 'Biten, hata veren ve seni bekleyen görevler.',
    importance: Importance.high,
  );
  static const _quiet = AndroidNotificationChannel(
    'atn_quiet',
    'Sessiz',
    description: 'Düşük öncelikli bildirimler.',
    importance: Importance.low,
  );

  final _local = FlutterLocalNotificationsPlugin();
  bool _listening = false;

  AndroidFlutterLocalNotificationsPlugin? get _android =>
      _local.resolvePlatformSpecificImplementation<AndroidFlutterLocalNotificationsPlugin>();

  @override
  Future<void> initialize(
    PushConfig config, {
    required void Function(String taskRunId) onOpenTask,
    required void Function(String installationId) onRegistered,
  }) async {
    if (Firebase.apps.isEmpty) {
      await Firebase.initializeApp(
        options: FirebaseOptions(
          apiKey: config.apiKey!,
          appId: config.appId!,
          messagingSenderId: config.senderId!,
          projectId: config.projectId!,
        ),
      );
    } else if (Firebase.app().options.appId != config.appId) {
      // Varsayılan Firebase uygulaması çalışırken değiştirilemez.
      throw StateError('Sunucu değişti. Bildirimler için uygulamayı kapatıp yeniden açın.');
    }

    if (_listening) {
      return;
    }
    _listening = true;

    await _local.initialize(
      settings: const InitializationSettings(android: AndroidInitializationSettings('ic_notification')),
      onDidReceiveNotificationResponse: (response) => _open(response.payload, onOpenTask),
    );
    await _android?.createNotificationChannel(_tasks);
    await _android?.createNotificationChannel(_quiet);

    FirebaseMessaging.instance.onRegistered.listen(onRegistered);
    FirebaseMessaging.onMessageOpenedApp.listen((message) => _open(message.data['taskRunId'], onOpenTask));
    // Uygulama açıkken Android bildirimi kendisi göstermez.
    FirebaseMessaging.onMessage.listen((message) => unawaited(_show(message)));

    // Uygulama kapalıyken dokunulan bildirim: Firebase'in gösterdiği ya da bizim gösterdiğimiz.
    final initial = await FirebaseMessaging.instance.getInitialMessage();
    if (initial != null) {
      _open(initial.data['taskRunId'], onOpenTask);
      return;
    }
    final launch = await _local.getNotificationAppLaunchDetails();
    if (launch?.didNotificationLaunchApp ?? false) {
      _open(launch?.notificationResponse?.payload, onOpenTask);
    }
  }

  @override
  Future<bool> requestPermission() async => await _android?.requestNotificationsPermission() ?? false;

  @override
  Future<void> register() => FirebaseMessaging.instance.register();

  @override
  Future<void> cancelNotification(String tag) async {
    if (tag.isEmpty) {
      return;
    }
    await _android?.cancel(id: 0, tag: tag);
  }

  @override
  Future<void> clearNotifications() async => _android?.cancelAll();

  @override
  Future<void> unregister() async {
    if (Firebase.apps.isNotEmpty) {
      await FirebaseMessaging.instance.unregister();
    }
  }

  Future<void> _show(RemoteMessage message) async {
    final notification = message.notification;
    if (notification == null) {
      return;
    }

    final channel = notification.android?.channelId == _quiet.id ? _quiet : _tasks;
    final tag =
        _nonEmpty(notification.android?.tag) ??
        _nonEmpty(message.data['taskRunId']) ??
        _nonEmpty(message.data['notificationId']) ??
        message.messageId;

    await _local.show(
      // Firebase'in gösterdikleriyle aynı kimlik (0 + etiket): aynı görevin bildirimi tek kalır.
      id: 0,
      title: notification.title,
      body: notification.body,
      notificationDetails: NotificationDetails(
        android: AndroidNotificationDetails(
          channel.id,
          channel.name,
          channelDescription: channel.description,
          tag: tag,
          importance: channel.importance,
          priority: channel == _tasks ? Priority.high : Priority.low,
          styleInformation: BigTextStyleInformation(notification.body ?? ''),
        ),
      ),
      payload: message.data['taskRunId'] as String?,
    );
  }

  static String? _nonEmpty(Object? value) => value is String && value.isNotEmpty ? value : null;

  static void _open(Object? taskRunId, void Function(String) onOpenTask) {
    if (taskRunId is String && taskRunId.isNotEmpty) {
      onOpenTask(taskRunId);
    }
  }
}
