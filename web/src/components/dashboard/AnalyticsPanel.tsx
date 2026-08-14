import React, { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import {
  Bar,
  CartesianGrid,
  ComposedChart,
  Line,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts';
import { AlertTriangle, BarChart3, Clock } from 'lucide-react';
import { api } from '@/lib/api-client';
import { formatDuration, formatRelativeTime } from '@/lib/utils';

/** Seçilebilir pencere uzunlukları. Backend 1-90 gün arasını kabul ediyor. */
const RANGES = [7, 14, 30] as const;

const AXIS_COLOR = 'rgba(148, 163, 184, 0.6)';

const TOOLTIP_STYLE = {
  backgroundColor: '#0f172a',
  borderColor: 'rgba(255,255,255,0.1)',
  borderRadius: '0.75rem',
  color: '#fff',
  fontSize: '12px',
} as const;

/**
 * Günlük başarı trendi, ortalama süre ve en sık hatalar.
 *
 * Veriyi panelin geri kalanından ayrı çekiyor: pencere kullanıcı tarafından değiştiriliyor
 * ve her değişiklikte tüm dashboard sorgusunu yeniden çalıştırmak, on saniyede bir yenilenen
 * sayaçları da gereksiz yere tazelerdi.
 */
export const AnalyticsPanel: React.FC = () => {
  const [days, setDays] = useState<number>(14);

  const { data, isLoading, isError } = useQuery({
    queryKey: ['dashboard-analytics', days],
    queryFn: () => api.getAnalytics(days),
    refetchInterval: 60000,
  });

  // Grafik tarihi kısa gösterir (14 gün için "03.08" yeterli), ipucu tam tarihi verir.
  const chartData = (data?.daily ?? []).map((point) => ({
    ...point,
    label: point.date.slice(5).replace('-', '.'),
    successPercent: Math.round(point.successRate * 100),
  }));

  const hasData = chartData.some((point) => point.totalCount > 0);

  return (
    <div className="p-6 rounded-2xl glass-panel space-y-5">
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
        <div>
          <h3 className="text-base font-bold text-white flex items-center gap-2">
            <BarChart3 className="w-4 h-4 text-blue-400" />
            Trend ve Hata Analizi
          </h3>
          <p className="text-xs text-slate-400 mt-1">
            Gün gün başarı oranı, ortalama süre ve en sık görülen hata sınıfları
          </p>
        </div>

        <div className="flex items-center gap-1 p-1 rounded-xl bg-slate-900/60 border border-slate-800">
          {RANGES.map((range) => (
            <button
              key={range}
              onClick={() => setDays(range)}
              className={`px-3 py-1.5 rounded-lg text-[11px] font-semibold transition-colors ${
                days === range
                  ? 'bg-blue-600 text-white'
                  : 'text-slate-400 hover:text-white'
              }`}
            >
              {range} gün
            </button>
          ))}
        </div>
      </div>

      {isError ? (
        <p className="text-xs text-slate-500 py-8 text-center">
          Analitik verisi alınamadı — API çevrimdışı olabilir.
        </p>
      ) : (
        <>
          <div className="grid grid-cols-2 lg:grid-cols-4 gap-4">
            <Metric label="Görev" value={String(data?.totalCount ?? 0)} />
            <Metric
              label="Başarı oranı"
              value={`${Math.round((data?.successRate ?? 0) * 100)}%`}
              tone="text-emerald-400"
            />
            <Metric label="Hatalı" value={String(data?.failedCount ?? 0)} tone="text-red-400" />
            <Metric
              label="Ortalama süre"
              value={formatDuration(data?.averageDurationMs ?? 0)}
              icon={<Clock className="w-3.5 h-3.5" />}
            />
          </div>

          <div className="h-56 w-full">
            {isLoading ? (
              <div className="h-full flex items-center justify-center text-xs text-slate-500">
                Yükleniyor...
              </div>
            ) : hasData ? (
              <ResponsiveContainer width="100%" height="100%">
                <ComposedChart data={chartData} margin={{ top: 8, right: 8, bottom: 0, left: -20 }}>
                  <CartesianGrid stroke="rgba(255,255,255,0.05)" vertical={false} />
                  <XAxis dataKey="label" stroke={AXIS_COLOR} fontSize={11} tickLine={false} />
                  <YAxis stroke={AXIS_COLOR} fontSize={11} tickLine={false} allowDecimals={false} />

                  {/* Başarı oranı yüzdedir; görev sayısıyla aynı eksende çizilirse
                      yoğun günlerde çizgi tabana yapışır. */}
                  <YAxis
                    yAxisId="rate"
                    orientation="right"
                    domain={[0, 100]}
                    stroke={AXIS_COLOR}
                    fontSize={11}
                    tickLine={false}
                    unit="%"
                  />
                  <Tooltip contentStyle={TOOLTIP_STYLE} labelFormatter={(label) => `Gün: ${label}`} />
                  <Bar dataKey="succeededCount" name="Başarılı" stackId="tasks" fill="#10b981" radius={[0, 0, 0, 0]} />
                  <Bar dataKey="failedCount" name="Hatalı" stackId="tasks" fill="#ef4444" radius={[4, 4, 0, 0]} />
                  <Line
                    yAxisId="rate"
                    type="monotone"
                    dataKey="successPercent"
                    name="Başarı %"
                    stroke="#38bdf8"
                    strokeWidth={2}
                    dot={false}
                  />
                </ComposedChart>
              </ResponsiveContainer>
            ) : (
              <div className="h-full flex items-center justify-center text-xs text-slate-500">
                Bu pencerede kayıtlı görev yok.
              </div>
            )}
          </div>

          <div className="pt-4 border-t border-white/5 space-y-3">
            <h4 className="text-xs font-bold text-white flex items-center gap-2">
              <AlertTriangle className="w-3.5 h-3.5 text-amber-400" />
              En sık hatalar
            </h4>

            {data && data.topErrors.length > 0 ? (
              <div className="overflow-x-auto">
                <table className="w-full text-left text-xs">
                  <thead>
                    <tr className="border-b border-white/10 text-slate-400">
                      <th className="py-2 px-3 font-semibold">Sınıf</th>
                      <th className="py-2 px-3 font-semibold">Adet</th>
                      <th className="py-2 px-3 font-semibold">Örnek mesaj</th>
                      <th className="py-2 px-3 font-semibold text-right">Son görülme</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-white/5">
                    {data.topErrors.map((group) => (
                      <tr key={group.signature} className="hover:bg-slate-800/40 transition-colors">
                        <td className="py-2.5 px-3 font-mono font-semibold text-red-300 whitespace-nowrap">
                          {group.signature}
                        </td>
                        <td className="py-2.5 px-3 font-bold text-white">{group.count}</td>
                        <td className="py-2.5 px-3 text-slate-400 max-w-md truncate" title={group.sampleMessage}>
                          {group.sampleMessage || '—'}
                        </td>
                        <td className="py-2.5 px-3 text-right text-slate-400 whitespace-nowrap">
                          {formatRelativeTime(group.lastSeenAt)}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            ) : (
              <p className="text-xs text-slate-500 py-3">Bu pencerede hata alan görev yok 🎉</p>
            )}
          </div>
        </>
      )}
    </div>
  );
};

const Metric: React.FC<{
  label: string;
  value: string;
  tone?: string;
  icon?: React.ReactNode;
}> = ({ label, value, tone = 'text-white', icon }) => (
  <div className="p-3 rounded-xl bg-slate-900/60 border border-slate-800">
    <span className="text-[11px] text-slate-400 font-medium flex items-center gap-1.5">
      {icon}
      {label}
    </span>
    <p className={`text-lg font-black mt-1 ${tone}`}>{value}</p>
  </div>
);
