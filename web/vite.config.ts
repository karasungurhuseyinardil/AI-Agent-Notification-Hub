import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
import tailwindcss from '@tailwindcss/vite';
import { fileURLToPath } from 'url';
import path from 'path';
import http from 'node:http';
import { backendAutostart } from './vite-plugins/backend-autostart.ts';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);

const apiProjectDir = path.resolve(__dirname, '../backend/src/AiTaskNotifier.Api');

// Node varsayılan agent'ı keep-alive soketini yeniden kullanıyor. Kestrel aynı anda
// o soketi kapatınca istek ECONNRESET alıyor ve Vite proxy'si bunu 502 Bad Gateway'e
// çeviriyor (özellikle bir süre boşta kaldıktan sonra atılan DELETE gibi isteklerde).
// Dev proxy'de her istek yeni bağlantı açsın; maliyeti ihmal edilebilir.
const backendAgent = new http.Agent({ keepAlive: false });

const backendProxy = {
  target: 'http://localhost:5130',
  changeOrigin: true,
  agent: backendAgent,
  timeout: 30_000,
  proxyTimeout: 30_000,
};

// https://vite.dev/config/
export default defineConfig({
  plugins: [react(), tailwindcss(), backendAutostart({ projectDir: apiProjectDir })],
  resolve: {
    alias: {
      '@': path.resolve(__dirname, './src'),
    },
  },
  server: {
    proxy: {
      // Düz metin anahtar önek eşleşmesidir; '/api' yazılırsa panelin kendi '/api-keys'
      // yolu da backend'e gider ve sayfa yenilendiğinde 404 alınır. '^' ile başlayan
      // anahtarı Vite düzenli ifade olarak değerlendirir: yalnızca '/api/' ile
      // başlayanlar proxy'lenir.
      '^/api/': backendProxy,
      '/health': backendProxy,
    },
  },
});
