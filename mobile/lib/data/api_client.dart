import 'dart:convert';

import 'package:dio/dio.dart';

import 'models.dart';

/// Kullanıcıya gösterilebilir bir mesajla gelen istek hatası.
class ApiException implements Exception {
  const ApiException(this.message, {this.status});

  final String message;

  /// HTTP durumu; sunucuya hiç ulaşılamadıysa `null`.
  final int? status;

  bool get isOffline => status == null;

  @override
  String toString() => message;
}

/// AI Task Notifier HTTP istemcisi.
class ApiClient {
  ApiClient({required Uri server, String? apiKey, this.onUnauthorized, HttpClientAdapter? adapter})
    : _dio = Dio(
        BaseOptions(
          baseUrl: server.toString(),
          connectTimeout: const Duration(seconds: 15),
          receiveTimeout: const Duration(seconds: 30),
          headers: {'X-Api-Key': ?apiKey},
        ),
      ) {
    if (adapter != null) {
      _dio.httpClientAdapter = adapter;
    }
  }

  final Dio _dio;

  /// Anahtar sunucuda iptal edildiğinde bir kez haber verir.
  final void Function()? onUnauthorized;

  void close() => _dio.close(force: true);

  Future<DashboardStats> dashboard() async => DashboardStats.fromJson(await dashboardJson());

  Future<Json> dashboardJson() async => await _get('/api/dashboard/stats', {'recent': 100}) as Json;

  Future<Json> tasksJson({String? search, TaskStatus? status, bool onlyActive = false, int page = 1}) async =>
      await _get('/api/tasks', {
            if (search != null && search.isNotEmpty) 'search': search,
            'status': ?status?.wireName,
            if (onlyActive) 'onlyActive': true,
            'page': page,
            'pageSize': 30,
          })
          as Json;

  Future<TaskDetail> task(String id) async => TaskDetail.fromJson(await _get('/api/tasks/$id') as Json);

  Future<List<TaskLog>> taskLogs(String id) async => [
    for (final item in await _get('/api/tasks/$id/logs') as List) TaskLog.fromJson(item as Json),
  ];

  Future<void> cancelTask(String id) =>
      _send('POST', '/api/tasks/$id/cancel', body: {'reason': 'Telefondan iptal edildi.', 'notify': false});

  Future<void> deleteTask(String id) => _send('DELETE', '/api/tasks/$id');

  Future<Json> notificationsJson({int page = 1}) async =>
      await _get('/api/notifications', {'page': page, 'pageSize': 30}) as Json;

  Future<void> deleteNotification(String id) => _send('DELETE', '/api/notifications/$id');

  Future<PushConfig> pushConfig() async => PushConfig.fromJson(await _get('/api/devices/push-config') as Json);

  /// Telefonu kaydeder, sunucudaki kimliğini döner.
  Future<String> registerDevice({required String installationId, required String name}) async {
    final response = await _send(
      'POST',
      '/api/devices',
      body: {'token': installationId, 'name': name, 'platform': 'android'},
    );
    return (response.data as Json)['id'] as String;
  }

  Future<void> deleteDevice(String id) => _send('DELETE', '/api/devices/$id');

  /// Yalnızca bu telefona deneme bildirimi gönderir; başarısızsa nedeniyle hata fırlatır.
  Future<void> testDevice(String id) async {
    final response = await _send('POST', '/api/devices/$id/test');
    final body = response.data as Json;
    if (body['isSuccess'] != true) {
      throw ApiException(body['error'] as String? ?? 'Bildirim gönderilemedi.', status: response.statusCode);
    }
  }

  Future<void> revokeCurrentKey() => _send('DELETE', '/api/api-keys/current');

  /// E-posta ve parolayla bu telefona özel bir anahtar üretir.
  ///
  /// Parola ve oturum çerezi saklanmaz; oturum anahtar alınır alınmaz kapatılır. Telefon
  /// kaybolduğunda panelden yalnızca bu anahtarı iptal etmek yeterli olur.
  Future<String> createKeyWithPassword({
    required String email,
    required String password,
    required String deviceName,
  }) async {
    final login = await _send(
      'POST',
      '/api/auth/login',
      body: {'email': email, 'password': password},
      unauthorizedMessage: 'E-posta ya da parola yanlış.',
    );

    final cookie = [
      for (final header in login.headers['set-cookie'] ?? const <String>[]) header.split(';').first,
    ].join('; ');

    if (cookie.isEmpty) {
      throw const ApiException('Sunucu oturum açmadı. Adresi kontrol edin.', status: 200);
    }

    try {
      final created = await _send(
        'POST',
        '/api/api-keys',
        body: {'name': 'Mobil: $deviceName', 'scopes': 'TaskRead, TaskWrite'},
        cookie: cookie,
      );

      return (created.data as Json)['key'] as String;
    } finally {
      try {
        await _send('POST', '/api/auth/logout', cookie: cookie);
      } on ApiException {
        // Çerez zaten saklanmıyor; kapatma başarısız olsa da kendi süresinde düşer.
      }
    }
  }

  /// Görev değişikliklerini canlı dinler. Akış, bağlantı koptuğunda biter.
  Stream<Json> taskEvents({CancelToken? cancelToken, void Function()? onOpen}) async* {
    final Response<ResponseBody> response;
    try {
      response = await _dio.get<ResponseBody>(
        '/api/tasks/stream',
        cancelToken: cancelToken,
        options: Options(
          responseType: ResponseType.stream,
          // Sunucu 20 saniyede bir kalp atışı yolluyor; iki atış kaçarsa bağlantı ölmüştür.
          receiveTimeout: const Duration(seconds: 50),
          headers: {'Accept': 'text/event-stream'},
        ),
      );
    } on DioException catch (error) {
      throw _translate(error);
    }

    onOpen?.call();

    final lines = response.data!.stream.cast<List<int>>().transform(utf8.decoder).transform(const LineSplitter());

    await for (final line in lines) {
      if (line.startsWith('data:')) {
        yield jsonDecode(line.substring(5)) as Json;
      }
    }
  }

  Future<Object?> _get(String path, [Json? query]) async {
    try {
      return (await _dio.get<Object?>(path, queryParameters: query)).data;
    } on DioException catch (error) {
      throw _translate(error);
    }
  }

  Future<Response<Object?>> _send(
    String method,
    String path, {
    Json? body,
    String? cookie,
    String? unauthorizedMessage,
  }) async {
    try {
      return await _dio.request<Object?>(
        path,
        data: body,
        options: Options(method: method, headers: {'Cookie': ?cookie}),
      );
    } on DioException catch (error) {
      throw _translate(error, unauthorizedMessage: unauthorizedMessage);
    }
  }

  ApiException _translate(DioException error, {String? unauthorizedMessage}) {
    final status = error.response?.statusCode;

    if (status == null) {
      return const ApiException('Sunucuya ulaşılamadı. Bağlantıyı ve adresi kontrol edin.');
    }
    if (status == 401) {
      if (unauthorizedMessage == null) {
        onUnauthorized?.call();
      }
      return ApiException(unauthorizedMessage ?? 'Anahtar geçersiz ya da iptal edilmiş.', status: status);
    }

    final body = error.response?.data;
    final detail = body is Map ? (_firstValidationError(body) ?? body['detail'] ?? body['title']) : null;

    return ApiException(switch (status) {
      403 => 'Bu anahtarın buna yetkisi yok.',
      429 => 'Çok fazla deneme yapıldı. Bir dakika sonra yeniden deneyin.',
      _ => detail is String ? detail : 'Sunucu hata döndürdü ($status).',
    }, status: status);
  }

  static String? _firstValidationError(Map<dynamic, dynamic> body) {
    final errors = body['errors'];
    if (errors is! Map || errors.isEmpty) {
      return null;
    }
    final first = errors.values.first;
    return first is List && first.isNotEmpty ? '${first.first}' : null;
  }
}
