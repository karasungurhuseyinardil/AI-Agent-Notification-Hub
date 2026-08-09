import { spawn, type ChildProcess } from 'node:child_process';
import net from 'node:net';
import path from 'node:path';
import type { Plugin } from 'vite';

const BACKEND_HOST = '127.0.0.1';
const BACKEND_PORT = 5130;

/** Port dinleniyor mu? Dinleniyorsa backend zaten ayakta, ikinci kopya başlatmayız. */
function isPortListening(host: string, port: number, timeoutMs = 600): Promise<boolean> {
  return new Promise((resolve) => {
    const socket = net.createConnection({ host, port });
    const done = (result: boolean) => {
      socket.destroy();
      resolve(result);
    };
    socket.setTimeout(timeoutMs);
    socket.once('connect', () => done(true));
    socket.once('timeout', () => done(false));
    socket.once('error', () => done(false));
  });
}

/**
 * Windows'ta `dotnet run` kendi altında ayrı bir uygulama süreci doğurur.
 * Sadece parent'ı öldürmek Kestrel'i 5130'da asılı bırakır; ağaç halinde kapatıyoruz.
 */
function killProcessTree(child: ChildProcess): void {
  if (child.exitCode !== null || child.signalCode !== null) {
    return;
  }

  if (process.platform === 'win32' && child.pid) {
    spawn('taskkill', ['/pid', String(child.pid), '/t', '/f'], { stdio: 'ignore' });
    return;
  }

  child.kill('SIGTERM');
}

function pipeWithPrefix(stream: NodeJS.ReadableStream | null, write: (line: string) => void): void {
  if (!stream) return;
  let buffer = '';
  stream.setEncoding('utf8');
  stream.on('data', (chunk: string) => {
    buffer += chunk;
    const lines = buffer.split(/\r?\n/);
    buffer = lines.pop() ?? '';
    for (const line of lines) {
      if (line.trim()) write(line);
    }
  });
}

// Development'ta Serilog DBG/VRB seviyesinde her EF sorgusunu basıyor; Vite konsolunu
// boğmasın diye varsayılan olarak süzüyoruz. Hepsini görmek için: ATN_BACKEND_LOGS=all
const NOISY_LEVEL = /\[\d{2}:\d{2}:\d{2} (DBG|VRB)\]/;

function isNoise(line: string): boolean {
  if (process.env.ATN_BACKEND_LOGS === 'all') return false;
  return NOISY_LEVEL.test(line);
}

export interface BackendAutostartOptions {
  /** AiTaskNotifier.Api.csproj'un bulunduğu klasör (vite.config.ts'e göre çözülmüş mutlak yol). */
  projectDir: string;
}

/**
 * `npm run dev` çalıştığında backend'i de ayağa kaldırır; elle `dotnet run` yazmaya gerek kalmaz.
 * Kapatmak için: ATN_AUTOSTART_BACKEND=0 npm run dev
 */
export function backendAutostart({ projectDir }: BackendAutostartOptions): Plugin {
  let child: ChildProcess | null = null;
  let stopping = false;

  return {
    name: 'atn:backend-autostart',
    apply: 'serve',

    async configureServer(server) {
      const logger = server.config.logger;

      if (process.env.ATN_AUTOSTART_BACKEND === '0') {
        logger.info('[backend] otomatik başlatma kapalı (ATN_AUTOSTART_BACKEND=0)');
        return;
      }

      if (await isPortListening(BACKEND_HOST, BACKEND_PORT)) {
        logger.info(`[backend] zaten çalışıyor (http://localhost:${BACKEND_PORT})`);
        return;
      }

      logger.info(`[backend] başlatılıyor: dotnet run --project ${path.basename(projectDir)}`);

      child = spawn(
        process.platform === 'win32' ? 'dotnet.exe' : 'dotnet',
        ['run', '--project', projectDir, '--no-launch-profile'],
        {
          cwd: projectDir,
          env: {
            ...process.env,
            ASPNETCORE_ENVIRONMENT: process.env.ASPNETCORE_ENVIRONMENT ?? 'Development',
            ASPNETCORE_URLS: `http://localhost:${BACKEND_PORT}`,
            DOTNET_NOLOGO: '1',
          },
          stdio: ['ignore', 'pipe', 'pipe'],
          windowsHide: true,
        },
      );

      pipeWithPrefix(child.stdout, (line) => {
        if (!isNoise(line)) logger.info(`[backend] ${line}`);
      });
      pipeWithPrefix(child.stderr, (line) => {
        if (!isNoise(line)) logger.warn(`[backend] ${line}`);
      });

      child.on('error', (error) => {
        const hint =
          (error as NodeJS.ErrnoException).code === 'ENOENT'
            ? " — 'dotnet' PATH üzerinde bulunamadı, .NET SDK kurulu mu?"
            : '';
        logger.warn(`[backend] başlatılamadı: ${error.message}${hint}`);
        logger.warn('[backend] arayüz çevrimdışı modda açılacak; API çağrıları başarısız olacak.');
        child = null;
      });

      child.on('exit', (code, signal) => {
        if (!stopping) {
          logger.warn(`[backend] süreç sonlandı (code=${code}, signal=${signal ?? '-'})`);
        }
        child = null;
      });

      // Kestrel dinlemeye başlayınca tek satır onay ver; UI'daki durum rozeti de yeşile döner.
      void (async () => {
        for (let attempt = 0; attempt < 60; attempt++) {
          if (!child || stopping) return;
          if (await isPortListening(BACKEND_HOST, BACKEND_PORT)) {
            logger.info(`[backend] hazır: http://localhost:${BACKEND_PORT}`);
            return;
          }
          await new Promise((resolve) => setTimeout(resolve, 1000));
        }
      })();

      const shutdown = () => {
        stopping = true;
        if (child) killProcessTree(child);
      };

      server.httpServer?.once('close', shutdown);
      process.once('exit', shutdown);
      process.once('SIGINT', shutdown);
      process.once('SIGTERM', shutdown);
    },

    closeBundle() {
      stopping = true;
      if (child) killProcessTree(child);
    },
  };
}
