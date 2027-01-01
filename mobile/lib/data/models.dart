typedef Json = Map<String, dynamic>;

DateTime? _date(Object? value) => value == null ? null : DateTime.parse(value as String).toLocal();

int _int(Object? value) => (value as num?)?.toInt() ?? 0;

/// Görevin durumu. Sunucunun sonradan ekleyeceği bir değer uygulamayı düşürmesin diye
/// tanınmayan her şey [unknown] olur.
enum TaskStatus {
  pending,
  running,
  waiting,
  buildRunning,
  testsRunning,
  succeeded,
  failed,
  cancelled,
  timedOut,
  unknown;

  static TaskStatus parse(Object? value) {
    final name = '$value'.toLowerCase();
    return values.firstWhere((status) => status.name.toLowerCase() == name, orElse: () => unknown);
  }

  /// Sunucunun beklediği yazım (`TimedOut` gibi).
  String get wireName => name[0].toUpperCase() + name.substring(1);
}

class TaskSummary {
  const TaskSummary({
    required this.id,
    required this.title,
    required this.status,
    required this.startedAt,
    required this.isTerminal,
    this.interrupted = false,
    this.completedAt,
    this.durationMs,
    this.project,
    this.branch,
    this.machineName,
    this.agentName,
    this.errorMessage,
  });

  factory TaskSummary.fromJson(Json json) => TaskSummary(
    id: json['id'] as String,
    title: json['title'] as String? ?? '',
    status: TaskStatus.parse(json['status']),
    startedAt: _date(json['startedAt']) ?? DateTime.now(),
    isTerminal: json['isTerminal'] as bool? ?? false,
    interrupted: json['interruptedByUser'] as bool? ?? false,
    completedAt: _date(json['completedAt']),
    durationMs: (json['durationMs'] as num?)?.toInt(),
    project: json['project'] as String?,
    branch: json['branch'] as String?,
    machineName: json['machineName'] as String?,
    agentName: json['agentName'] as String?,
    errorMessage: json['errorMessage'] as String?,
  );

  final String id;
  final String title;
  final TaskStatus status;
  final DateTime startedAt;
  final bool isTerminal;
  final bool interrupted;
  final DateTime? completedAt;
  final int? durationMs;
  final String? project;
  final String? branch;
  final String? machineName;
  final String? agentName;
  final String? errorMessage;
}

class StatusChange {
  const StatusChange({required this.to, required this.at, this.note});

  factory StatusChange.fromJson(Json json) => StatusChange(
    to: TaskStatus.parse(json['toStatus']),
    at: _date(json['occurredAt']) ?? DateTime.now(),
    note: json['note'] as String?,
  );

  final TaskStatus to;
  final DateTime at;
  final String? note;
}

class TaskDetail {
  const TaskDetail({
    required this.summary,
    required this.history,
    this.description,
    this.resultText,
    this.errorFile,
    this.errorLine,
    this.changedFileCount,
    this.testsPassed,
    this.testsTotal,
    this.totalTokens,
    this.costUsd,
    this.aiModel,
    this.commitSha,
    this.pullRequestUrl,
  });

  factory TaskDetail.fromJson(Json json) => TaskDetail(
    summary: TaskSummary.fromJson(json),
    history: [for (final item in json['statusHistory'] as List? ?? const []) StatusChange.fromJson(item as Json)],
    description: json['description'] as String?,
    resultText: json['summary'] as String?,
    errorFile: json['errorFile'] as String?,
    errorLine: (json['errorLine'] as num?)?.toInt(),
    changedFileCount: (json['changedFileCount'] as num?)?.toInt(),
    testsPassed: (json['testsPassed'] as num?)?.toInt(),
    testsTotal: (json['testsTotal'] as num?)?.toInt(),
    totalTokens: (json['totalTokens'] as num?)?.toInt(),
    costUsd: (json['costUsd'] as num?)?.toDouble(),
    aiModel: json['aiModel'] as String?,
    commitSha: json['commitSha'] as String?,
    pullRequestUrl: json['pullRequestUrl'] as String?,
  );

  final TaskSummary summary;
  final List<StatusChange> history;
  final String? description;
  final String? resultText;
  final String? errorFile;
  final int? errorLine;
  final int? changedFileCount;
  final int? testsPassed;
  final int? testsTotal;
  final int? totalTokens;
  final double? costUsd;
  final String? aiModel;
  final String? commitSha;
  final String? pullRequestUrl;
}

class TaskLog {
  const TaskLog({required this.level, required this.message, required this.at});

  factory TaskLog.fromJson(Json json) => TaskLog(
    level: json['level'] as String? ?? 'Information',
    message: json['message'] as String? ?? '',
    at: _date(json['createdAt']) ?? DateTime.now(),
  );

  final String level;
  final String message;
  final DateTime at;

  bool get isError => level == 'Error' || level == 'Critical';
}

class DashboardStats {
  const DashboardStats({
    required this.activeCount,
    required this.waitingCount,
    required this.todayCount,
    required this.successRate,
    required this.tokensToday,
    required this.recentTasks,
    this.undelivered = 0,
    this.undeliveredReason,
  });

  factory DashboardStats.fromJson(Json json) => DashboardStats(
    activeCount: _int(json['activeCount']),
    waitingCount: _int(json['waitingCount']),
    todayCount: _int(json['todayCount']),
    successRate: (json['successRate'] as num?)?.toDouble() ?? 0,
    tokensToday: _int(((json['tokenUsage'] as Json?)?['today'] as Json?)?['totalTokens']),
    recentTasks: [for (final item in json['recentTasks'] as List? ?? const []) TaskSummary.fromJson(item as Json)],
    undelivered: _int((json['notifications'] as Json?)?['recentlyFailed']),
    undeliveredReason: (json['notifications'] as Json?)?['recentError'] as String?,
  );

  final int activeCount;
  final int waitingCount;
  final int todayCount;

  /// 0 ile 1 arası.
  final double successRate;
  final int tokensToday;
  final List<TaskSummary> recentTasks;

  /// Son 24 saatte hiçbir denemede gönderilemeyen bildirimler.
  final int undelivered;
  final String? undeliveredReason;
}

class NotificationItem {
  const NotificationItem({
    required this.id,
    required this.channel,
    required this.title,
    required this.body,
    required this.status,
    required this.createdAt,
    this.taskRunId,
    this.lastError,
  });

  factory NotificationItem.fromJson(Json json) => NotificationItem(
    id: json['id'] as String,
    channel: json['channel'] as String? ?? '',
    title: json['title'] as String? ?? '',
    body: json['body'] as String? ?? '',
    status: json['status'] as String? ?? '',
    createdAt: _date(json['createdAt']) ?? DateTime.now(),
    taskRunId: json['taskRunId'] as String?,
    lastError: json['lastError'] as String?,
  );

  final String id;
  final String channel;
  final String title;
  final String body;
  final String status;
  final DateTime createdAt;
  final String? taskRunId;
  final String? lastError;

  bool get isFailed => status == 'Failed';
}

class Paged<T> {
  const Paged({required this.items, required this.page, required this.hasNext});

  factory Paged.fromJson(Json json, T Function(Json) parse) => Paged(
    items: [for (final item in json['items'] as List? ?? const []) parse(item as Json)],
    page: _int(json['page']),
    hasNext: json['hasNextPage'] as bool? ?? false,
  );

  final List<T> items;
  final int page;
  final bool hasNext;
}

/// Sunucunun verdiği Firebase istemci ayarları.
class PushConfig {
  const PushConfig({required this.enabled, this.projectId, this.appId, this.apiKey, this.senderId});

  factory PushConfig.fromJson(Json json) => PushConfig(
    enabled: json['enabled'] as bool? ?? false,
    projectId: json['projectId'] as String?,
    appId: json['appId'] as String?,
    apiKey: json['apiKey'] as String?,
    senderId: json['senderId'] as String?,
  );

  final bool enabled;
  final String? projectId;
  final String? appId;
  final String? apiKey;
  final String? senderId;

  bool get isUsable => enabled && projectId != null && appId != null && apiKey != null && senderId != null;

  Json toJson() => {'enabled': enabled, 'projectId': projectId, 'appId': appId, 'apiKey': apiKey, 'senderId': senderId};
}
