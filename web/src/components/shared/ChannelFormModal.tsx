import React, { useState } from 'react';
import { AlertCircle, Loader2, X } from 'lucide-react';
import { api } from '@/lib/api-client';
import { cn } from '@/lib/utils';
import type {
  NotificationChannelConfig,
  NotificationChannelType,
  NotificationPriority,
  TaskRunStatus,
} from '@/lib/types';

/** Sağlayıcısı yazılmış kanallar. Diğerleri seçilebilir ama bildirim üretmez. */
const ImplementedChannels: NotificationChannelType[] = ['Ntfy', 'GitHub', 'GitLab', 'MobileApp'];

/** Görev sonucunu PR/MR yorumu olarak yazan kanallar; ayar alanları ntfy'den farklı. */
const CommentChannels: NotificationChannelType[] = ['GitHub', 'GitLab'];

const Channels: NotificationChannelType[] = [
  'Ntfy',
  'GitHub',
  'GitLab',
  'Telegram',
  'Discord',
  'Slack',
  'Email',
  'WhatsApp',
  'Webhook',
];

/** Kanal türüne göre önerilen ad. Kullanıcı kendi adını yazdıysa dokunulmaz. */
function defaultName(channel: NotificationChannelType): string {
  if (channel === 'Ntfy') return 'Telefon (ntfy)';
  if (channel === 'GitHub') return 'GitHub PR yorumu';
  if (channel === 'GitLab') return 'GitLab MR notu';
  return channel;
}

const Priorities: NotificationPriority[] = ['Min', 'Low', 'Default', 'High', 'Urgent'];

/**
 * ntfy'ye gönderilen sabit öncelik. Android bildirim gölgesi önce kanal önemine göre kova
 * sıralar, saat yalnızca kova içinde işler; ntfy uygulaması her öncelik için ayrı kanal
 * açtığından "bekliyor" bildirimi kendinden yeni "tamamlandı" bildiriminin üstünde kalır.
 * Hepsini tek seviyeye sabitlemek listeyi saf zaman sırasına döndürür.
 */
const FlattenOptions: { value: string; label: string }[] = [
  { value: '2', label: 'Hepsi düşük (sessiz)' },
  { value: '3', label: 'Hepsi normal (önerilen)' },
  { value: '4', label: 'Hepsi yüksek (titreşim)' },
  { value: '5', label: 'Hepsi acil' },
  { value: 'off', label: 'Kapalı — duruma göre değişsin' },
];

const DefaultFlatten = '3';

const Statuses: TaskRunStatus[] = [
  'Pending',
  'Running',
  'Waiting',
  'BuildRunning',
  'TestsRunning',
  'Succeeded',
  'Failed',
  'Cancelled',
  'TimedOut',
];

/** Sunucunun sır sayıp maskelediği ayar anahtarları. */
const SecretKeys = ['token', 'secret', 'password', 'apikey', 'key'];

/** Ayar anahtarını harf büyüklüğüne bakmadan okur; sunucu tarafı da öyle çözüyor. */
const readSetting = (settings: Record<string, string> | undefined, key: string): string | undefined =>
  Object.entries(settings ?? {}).find(
    ([name]) => name.toLowerCase() === key.toLowerCase(),
  )?.[1];

const isSecretKey = (key: string) =>
  SecretKeys.some((fragment) => key.toLowerCase().includes(fragment));

interface ChannelFormModalProps {
  /** Düzenlenecek kanal; yoksa yeni kayıt açılır. */
  channel?: NotificationChannelConfig;
  onClose: () => void;
  onSaved: () => void;
}

/**
 * Bildirim kanalı ekleme ve düzenleme kutusu.
 *
 * Sır içeren ayarlar (token gibi) sunucudan maskelenmiş geliyor. Bu yüzden düzenlemede
 * boş başlarlar ve yalnızca kullanıcı yeni bir değer yazarsa gönderilirler — maskeli
 * metni geri göndermek, gerçek değerin üzerine `****abcd` yazmak olurdu.
 */
export const ChannelFormModal: React.FC<ChannelFormModalProps> = ({ channel, onClose, onSaved }) => {
  const isEditing = channel !== undefined;

  const [type, setType] = useState<NotificationChannelType>(channel?.channel ?? 'Ntfy');
  const [name, setName] = useState(channel?.name ?? defaultName('Ntfy'));
  const [isEnabled, setIsEnabled] = useState(channel?.isEnabled ?? true);
  const [server, setServer] = useState(readSetting(channel?.settings, 'server') ?? 'https://ntfy.sh');
  const [topic, setTopic] = useState(readSetting(channel?.settings, 'topic') ?? '');
  const [token, setToken] = useState('');
  const [repository, setRepository] = useState(readSetting(channel?.settings, 'repository') ?? '');
  const [apiUrl, setApiUrl] = useState(readSetting(channel?.settings, 'apiUrl') ?? '');
  const [issueNumber, setIssueNumber] = useState(readSetting(channel?.settings, 'issueNumber') ?? '');
  const [flatten, setFlatten] = useState(
    () => readSetting(channel?.settings, 'flattenPriority') ?? DefaultFlatten,
  );
  const [priority, setPriority] = useState<NotificationPriority>(channel?.minimumPriority ?? 'Min');
  const [triggers, setTriggers] = useState<TaskRunStatus[]>(channel?.triggerStatuses ?? []);
  const [error, setError] = useState<string | null>(null);
  const [isSaving, setIsSaving] = useState(false);

  const hasStoredToken = Object.keys(channel?.settings ?? {}).some(isSecretKey);
  const isCommentChannel = CommentChannels.includes(type);

  // Telefon kaydını uygulama kendisi açar; panelden yalnızca adı ve kuralları değişir.
  const isMobileApp = type === 'MobileApp';

  /**
   * Tür değişince ad da önerilen değere geçer — ama yalnızca kullanıcı adı kendi yazmadıysa.
   * Elle yazılmış bir adı ezmek, kaydettiği etiketi habersizce değiştirmek olurdu.
   */
  const changeType = (next: NotificationChannelType) => {
    setName((current) => (current === defaultName(type) ? defaultName(next) : current));
    setType(next);
  };

  const toggleTrigger = (status: TaskRunStatus) =>
    setTriggers((current) =>
      current.includes(status) ? current.filter((item) => item !== status) : [...current, status],
    );

  const handleSubmit = async (event: React.FormEvent) => {
    event.preventDefault();
    setError(null);
    setIsSaving(true);

    // Kanal türüne göre ayar seti değişiyor: ntfy sunucu+konu, yorum kanalları depo+jeton
    // istiyor. Karışık göndermek sunucuda "eksik ayar" hatası üretirdi.
    const settings: Record<string, string> = isMobileApp
      ? {}
      : isCommentChannel
      ? { repository: repository.trim() }
      : {
          server: server.trim() || 'https://ntfy.sh',
          topic: topic.trim(),
          flattenPriority: flatten,
        };

    if (isCommentChannel) {
      // Boş bırakılan alanlar açıkça "" gönderilir ki düzenlemede önceden kayıtlı değer temizlenebilsin.
      settings['apiUrl'] = apiUrl.trim();
      settings['issueNumber'] = issueNumber.trim();
    }

    if (token.trim().length > 0) {
      settings['token'] = token.trim();
    }

    try {
      const payload = {
        channel: type,
        name: name.trim(),
        isEnabled,
        settings,
        triggerStatuses: triggers,
        minimumPriority: priority,
      };

      if (isEditing) {
        await api.updateNotificationChannel(channel.id, payload);
      } else {
        await api.createNotificationChannel(payload);
      }

      onSaved();
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'Kanal kaydedilemedi.');
    } finally {
      setIsSaving(false);
    }
  };

  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/70 backdrop-blur-sm overflow-y-auto">
      <div className="relative w-full max-w-lg my-8 p-6 glass-panel rounded-2xl border border-white/10 shadow-2xl">
        <button onClick={onClose} className="absolute top-4 right-4 text-slate-400 hover:text-white">
          <X className="w-5 h-5" />
        </button>

        <h2 className="text-lg font-bold text-white mb-4">
          {isEditing ? 'Kanalı Düzenle' : 'Yeni Bildirim Kanalı'}
        </h2>

        <form onSubmit={handleSubmit} className="space-y-4 text-xs">
          <div className="grid grid-cols-2 gap-3">
            <div>
              <label className="block text-slate-300 mb-1">Kanal Türü</label>
              <select
                value={type}
                onChange={(event) => changeType(event.target.value as NotificationChannelType)}
                className="w-full px-3 py-2 rounded-xl bg-slate-900 border border-slate-700 text-white focus:outline-none focus:border-blue-500"
              >
                {(isMobileApp ? ([type] as NotificationChannelType[]) : Channels).map((item) => (
                  <option key={item} value={item}>
                    {item === 'MobileApp' ? 'Mobil uygulama' : item}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label className="block text-slate-300 mb-1">Ad</label>
              <input
                type="text"
                value={name}
                onChange={(event) => setName(event.target.value)}
                placeholder={defaultName(type)}
                className="w-full px-3 py-2 rounded-xl bg-slate-900 border border-slate-700 text-white focus:outline-none focus:border-blue-500"
                required
              />
            </div>
          </div>

          {!ImplementedChannels.includes(type) && (
            <p className="flex items-start gap-2 p-3 rounded-xl bg-amber-500/10 border border-amber-500/20 text-[11px] text-amber-300">
              <AlertCircle className="w-3.5 h-3.5 shrink-0 mt-px" />
              <span>
                {type} için henüz bir sağlayıcı yazılmadı. Kayıt oluşur ama bildirim üretmez.
              </span>
            </p>
          )}

          {isMobileApp ? (
            <p className="text-[11px] text-slate-500">
              Bu kayıt telefondaki uygulamadan geldi. Kaldırmak için uygulamadan çıkış yapın ya da
              kanalı silin.
            </p>
          ) : isCommentChannel ? (
            <>
              <div>
                <label className="block text-slate-300 mb-1">Depo</label>
                <input
                  type="text"
                  value={repository}
                  onChange={(event) => setRepository(event.target.value)}
                  placeholder={type === 'GitHub' ? 'sahip/depo' : 'grup/depo'}
                  className="w-full px-3 py-2 rounded-xl bg-slate-900 border border-slate-700 text-white font-mono focus:outline-none focus:border-blue-500"
                  required
                />
                <p className="text-[11px] text-slate-500 mt-1">
                  Yorumun yazılacağı depo. Görevin bildirdiği adres kullanılmıyor: hedefe kanal
                  sahibi karar vermeli, yoksa herhangi bir agent istediği depoya yorum
                  yazdırabilirdi.
                </p>
              </div>

              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="block text-slate-300 mb-1">
                    API adresi <span className="text-slate-500 font-normal">(isteğe bağlı)</span>
                  </label>
                  <input
                    type="url"
                    value={apiUrl}
                    onChange={(event) => setApiUrl(event.target.value)}
                    placeholder={type === 'GitHub' ? 'https://api.github.com' : 'https://gitlab.com/api/v4'}
                    className="w-full px-3 py-2 rounded-xl bg-slate-900 border border-slate-700 text-white font-mono focus:outline-none focus:border-blue-500"
                  />
                </div>

                <div>
                  <label className="block text-slate-300 mb-1">
                    Yedek issue no <span className="text-slate-500 font-normal">(isteğe bağlı)</span>
                  </label>
                  <input
                    type="text"
                    inputMode="numeric"
                    value={issueNumber}
                    onChange={(event) => setIssueNumber(event.target.value)}
                    placeholder="7"
                    className="w-full px-3 py-2 rounded-xl bg-slate-900 border border-slate-700 text-white font-mono focus:outline-none focus:border-blue-500"
                  />
                </div>
              </div>

              <p className="text-[11px] text-slate-500 -mt-1">
                Görev bir PR/MR'a bağlıysa yorum oraya yazılır. Değilse yedek issue numarası
                kullanılır; o da yoksa bildirim atlanır.
              </p>
            </>
          ) : (
            <>
              <div>
                <label className="block text-slate-300 mb-1">Sunucu</label>
                <input
                  type="url"
                  value={server}
                  onChange={(event) => setServer(event.target.value)}
                  placeholder="https://ntfy.sh"
                  className="w-full px-3 py-2 rounded-xl bg-slate-900 border border-slate-700 text-white font-mono focus:outline-none focus:border-blue-500"
                />
              </div>

              <div>
                <label className="block text-slate-300 mb-1">Konu (topic)</label>
                <input
                  type="text"
                  value={topic}
                  onChange={(event) => setTopic(event.target.value)}
                  placeholder="atn-gizli-konunuz"
                  className="w-full px-3 py-2 rounded-xl bg-slate-900 border border-slate-700 text-white font-mono focus:outline-none focus:border-blue-500"
                  required
                />
                <p className="text-[11px] text-slate-500 mt-1">
                  Konu adı bir paroladır: bilen herkes bildirimlerinizi okuyabilir ve o konuya mesaj
                  gönderebilir. Tahmin edilebilir bir ad vermeyin.
                </p>
              </div>

              <div>
                <label className="block text-slate-300 mb-1">Telefondaki öncelik</label>
                <select
                  value={flatten}
                  onChange={(event) => setFlatten(event.target.value)}
                  className="w-full px-3 py-2 rounded-xl bg-slate-900 border border-slate-700 text-white focus:outline-none focus:border-blue-500"
                >
                  {FlattenOptions.map((option) => (
                    <option key={option.value} value={option.value}>
                      {option.label}
                    </option>
                  ))}
                </select>
                <p className="text-[11px] text-slate-500 mt-1">
                  Android bildirimleri önce önceliğe, sonra saate göre sıralar. Tek seviyede
                  sabitlenince hepsi ters kronolojik gelir. "Kapalı" seçilirse bekleyen ve hatalı
                  görevler daha yüksek öncelikle gider ama gölgede yeni bildirimlerin üstüne çıkar.
                  Aşağıdaki "en düşük öncelik" eşiği bundan etkilenmez.
                </p>
              </div>
            </>
          )}

          {!isMobileApp && <div>
            <label className="block text-slate-300 mb-1">
              {isCommentChannel ? (
                'Erişim jetonu'
              ) : (
                <>
                  Erişim belirteci <span className="text-slate-500 font-normal">(isteğe bağlı)</span>
                </>
              )}
            </label>
            <input
              type="password"
              value={token}
              onChange={(event) => setToken(event.target.value)}
              placeholder={
                hasStoredToken
                  ? 'Değiştirmemek için boş bırakın'
                  : isCommentChannel
                    ? type === 'GitHub'
                      ? 'ghp_... (yalnızca yorum yazma yetkisi yeterli)'
                      : 'glpat_... (api kapsamı)'
                    : 'Korumalı ntfy sunucuları için'
              }
              className="w-full px-3 py-2 rounded-xl bg-slate-900 border border-slate-700 text-white font-mono focus:outline-none focus:border-blue-500"
              autoComplete="off"
              required={isCommentChannel && !hasStoredToken}
            />
          </div>}

          <div>
            <label className="block text-slate-300 mb-1">En düşük öncelik</label>
            <select
              value={priority}
              onChange={(event) => setPriority(event.target.value as NotificationPriority)}
              className="w-full px-3 py-2 rounded-xl bg-slate-900 border border-slate-700 text-white focus:outline-none focus:border-blue-500"
            >
              {Priorities.map((item) => (
                <option key={item} value={item}>
                  {item}
                </option>
              ))}
            </select>
            <p className="text-[11px] text-slate-500 mt-1">
              Bu eşiğin altındaki bildirimler bu kanala gönderilmez — agent açıkça istese bile.
              <br />
              <span className="text-slate-400">Default</span> seçmek "görev başladı / kuyruğa
              alındı" bildirimlerini susturur; bekleyen ve biten görev bildirimleri düşmeye
              devam eder.
            </p>
          </div>

          <div>
            <label className="block text-slate-300 mb-1.5">Tetikleyici durumlar</label>
            <div className="grid grid-cols-3 gap-1.5">
              {Statuses.map((status) => (
                <button
                  key={status}
                  type="button"
                  onClick={() => toggleTrigger(status)}
                  className={cn(
                    'px-2 py-1.5 rounded-lg border text-[11px] font-medium transition-colors',
                    triggers.includes(status)
                      ? 'bg-blue-600/20 border-blue-500/40 text-blue-300'
                      : 'bg-slate-900 border-slate-700 text-slate-400 hover:text-slate-200',
                  )}
                >
                  {status}
                </button>
              ))}
            </div>
            <p className="text-[11px] text-slate-500 mt-1">
              Hiçbiri seçilmezse varsayılan kural geçerlidir: yalnızca görev bittiğinde bildirim
              gider (başarılı, başarısız, iptal, zaman aşımı).
            </p>
          </div>

          <label className="flex items-center gap-2 text-slate-300">
            <input
              type="checkbox"
              checked={isEnabled}
              onChange={(event) => setIsEnabled(event.target.checked)}
              className="w-4 h-4 rounded border-slate-700 bg-slate-900"
            />
            Kanal etkin
          </label>

          {error && (
            <p role="alert" className="p-3 rounded-xl bg-red-500/10 border border-red-500/20 text-red-300">
              {error}
            </p>
          )}

          <div className="flex justify-end gap-2 pt-2">
            <button type="button" onClick={onClose} className="px-4 py-2 text-slate-400 hover:text-white">
              İptal
            </button>
            <button
              type="submit"
              disabled={isSaving}
              className="flex items-center gap-2 px-5 py-2 rounded-xl bg-blue-600 hover:bg-blue-500 disabled:opacity-60 text-white font-semibold shadow-lg shadow-blue-600/30"
            >
              {isSaving && <Loader2 className="w-3.5 h-3.5 animate-spin" />}
              {isEditing ? 'Kaydet' : 'Oluştur'}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
};
