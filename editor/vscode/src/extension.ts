import * as vscode from 'vscode';

/**
 * AI Task Notifier — VS Code eklentisi.
 *
 * Tek iş yapar: agent görevlerinin durumunu durum çubuğunda gösterir. Değişiklikler
 * backend'in SSE akışından gelir (`GET /api/tasks/stream`); akış kurulamazsa seyrek
 * yoklamaya düşer. Editörden görev açılmaz — görevleri agent'lar açar, eklenti yalnızca
 * bakar.
 */

/** Anahtarın saklandığı gizli depo anahtarı. Ayar dosyası paylaşılabilir, sır oraya yazılmaz. */
const SECRET_KEY = 'atn.apiKey';

interface DashboardStats {
  activeCount: number;
  waitingCount: number;
  todayCount: number;
  failedCount: number;
  successRate: number;
}

let statusBar: vscode.StatusBarItem;
let pollTimer: ReturnType<typeof setInterval> | undefined;
let streamAbort: AbortController | undefined;
let reconnectTimer: ReturnType<typeof setTimeout> | undefined;
let disposed = false;

export async function activate(context: vscode.ExtensionContext): Promise<void> {
  statusBar = vscode.window.createStatusBarItem(vscode.StatusBarAlignment.Right, 100);
  statusBar.command = 'atn.openPanel';
  statusBar.text = '$(pulse) ATN';
  statusBar.tooltip = 'AI Task Notifier';
  statusBar.show();

  context.subscriptions.push(
    statusBar,
    vscode.commands.registerCommand('atn.openPanel', () =>
      vscode.env.openExternal(vscode.Uri.parse(baseUrl())),
    ),
    vscode.commands.registerCommand('atn.refresh', () => refresh(context)),
    vscode.commands.registerCommand('atn.setApiKey', () => promptForApiKey(context)),
    vscode.workspace.onDidChangeConfiguration((event) => {
      if (event.affectsConfiguration('atn')) {
        restart(context);
      }
    }),
    { dispose: stop },
  );

  await refresh(context);
  void connectStream(context);
  startPolling(context);
}

export function deactivate(): void {
  stop();
}

function stop(): void {
  disposed = true;
  streamAbort?.abort();
  streamAbort = undefined;
  clearTimeout(reconnectTimer);
  reconnectTimer = undefined;

  if (pollTimer) {
    clearInterval(pollTimer);
    pollTimer = undefined;
  }
}

function restart(context: vscode.ExtensionContext): void {
  stop();
  disposed = false;
  void refresh(context);
  void connectStream(context);
  startPolling(context);
}

function config(): vscode.WorkspaceConfiguration {
  return vscode.workspace.getConfiguration('atn');
}

function baseUrl(): string {
  return (config().get<string>('url') ?? 'http://localhost:5130').replace(/\/+$/, '');
}

/**
 * Anahtarı önce gizli depodan okur; yoksa ayardan. Ayar yolu eski kurulumlar için duruyor
 * ve kullanıcı komutu bir kez çalıştırdığında devre dışı kalıyor.
 */
async function apiKey(context: vscode.ExtensionContext): Promise<string> {
  return (await context.secrets.get(SECRET_KEY)) ?? config().get<string>('apiKey') ?? '';
}

async function promptForApiKey(context: vscode.ExtensionContext): Promise<void> {
  const value = await vscode.window.showInputBox({
    title: 'AI Task Notifier API anahtarı',
    prompt: 'Anahtar VS Code gizli deposunda saklanır, ayar dosyasına yazılmaz.',
    password: true,
    ignoreFocusOut: true,
  });

  if (value === undefined) {
    return;
  }

  await context.secrets.store(SECRET_KEY, value.trim());
  restart(context);
}

function startPolling(context: vscode.ExtensionContext): void {
  const seconds = Math.max(10, config().get<number>('refreshSeconds') ?? 60);

  pollTimer = setInterval(() => void refresh(context), seconds * 1000);
}

async function refresh(context: vscode.ExtensionContext): Promise<void> {
  const key = await apiKey(context);

  if (!key) {
    statusBar.text = '$(key) ATN: anahtar yok';
    statusBar.tooltip = 'Anahtar girmek için tıklayın (AI Task Notifier: API anahtarını gir)';
    statusBar.command = 'atn.setApiKey';
    return;
  }

  statusBar.command = 'atn.openPanel';

  try {
    const response = await fetch(`${baseUrl()}/api/dashboard/stats?recent=1`, {
      headers: { 'X-Api-Key': key },
    });

    if (!response.ok) {
      render(undefined, `HTTP ${response.status}`);
      return;
    }

    render((await response.json()) as DashboardStats);
  } catch (error) {
    render(undefined, (error as Error).message);
  }
}

function render(stats?: DashboardStats, error?: string): void {
  if (!stats) {
    statusBar.text = '$(warning) ATN: bağlantı yok';
    statusBar.tooltip = `Backend'e ulaşılamadı: ${error ?? 'bilinmeyen hata'}`;
    return;
  }

  // Bekleyen görev en acil bilgi: agent izin istiyor ve iş orada duruyor.
  const icon = stats.waitingCount > 0 ? '$(question)' : stats.activeCount > 0 ? '$(sync~spin)' : '$(check)';

  const parts = [`${stats.activeCount} aktif`];
  if (stats.waitingCount > 0) parts.push(`${stats.waitingCount} bekliyor`);

  statusBar.text = `${icon} ATN: ${parts.join(' · ')}`;
  statusBar.tooltip = [
    `Bugün: ${stats.todayCount} görev`,
    `Başarı oranı: ${Math.round(stats.successRate * 100)}%`,
    `Hatalı: ${stats.failedCount}`,
    '',
    'Paneli açmak için tıklayın.',
  ].join('\n');
}

/**
 * Canlı akışı dinler. `EventSource` kullanılmıyor: kimlik `X-Api-Key` başlığıyla gidiyor ve
 * o API özel başlık koyamıyor. Kopuşta üstel geri çekilmeyle yeniden bağlanır; yoklama
 * zaten arka planda emniyet kemeri olarak duruyor.
 */
async function connectStream(context: vscode.ExtensionContext, attempt = 0): Promise<void> {
  if (disposed) {
    return;
  }

  // Kimlik okunmadan önce kaydediliyor: ayar o sırada değişirse stop() bu denemeyi de
  // iptal edebilsin, yoksa eski ve yeni akış birlikte açık kalırdı.
  const controller = new AbortController();
  streamAbort = controller;

  const key = await apiKey(context);

  if (!key || controller.signal.aborted) {
    return;
  }

  try {
    const response = await fetch(`${baseUrl()}/api/tasks/stream`, {
      headers: { 'X-Api-Key': key },
      signal: controller.signal,
    });

    if (!response.ok || !response.body) {
      scheduleReconnect(context, attempt + 1);
      return;
    }

    const reader = response.body.getReader();
    const decoder = new TextDecoder();
    let buffer = '';

    for (;;) {
      const { done, value } = await reader.read();
      if (done) break;

      buffer += decoder.decode(value, { stream: true });

      const frames = buffer.split('\n\n');
      buffer = frames.pop() ?? '';

      // Olayın içeriği kullanılmıyor: durum çubuğu sayaçları gösteriyor, tek satırlık
      // görev bilgisini değil. Her olayda özet yeniden okunuyor.
      if (frames.some((frame) => frame.startsWith('data:'))) {
        await refresh(context);
      }
    }

    scheduleReconnect(context, 0);
  } catch {
    // Bilerek iptal edildi (ayar değişti ya da eklenti kapandı): yerine yenisi açılıyor,
    // buradan da bağlanmak her ayar değişikliğinde fazladan bir akış bırakırdı.
    if (controller.signal.aborted) {
      return;
    }

    scheduleReconnect(context, attempt + 1);
  }
}

function scheduleReconnect(context: vscode.ExtensionContext, attempt: number): void {
  if (disposed) {
    return;
  }

  const delays = [1000, 2000, 5000, 10000, 30000];
  const delay = delays[Math.min(attempt, delays.length - 1)];

  reconnectTimer = setTimeout(() => void connectStream(context, attempt), delay);
}
