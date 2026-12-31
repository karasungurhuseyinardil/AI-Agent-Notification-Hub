import React, { useEffect, useRef, useState } from 'react';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { api, ApiError } from '@/lib/api-client';
import { StatusBadge } from '@/components/shared/StatusBadge';
import { formatDuration, formatRelativeTime } from '@/lib/utils';
import { Link } from 'react-router-dom';
import type { TaskKind, TaskRunSummary } from '@/lib/types';
import {
  Search,
  Plus,
  RefreshCw,
  X,
  Play,
  Square,
  Trash2,
  AlertTriangle,
  ChevronLeft,
  ChevronRight,
  ChevronsLeft,
  ChevronsRight
} from 'lucide-react';

// Sunucu sayfa boyutunu 200 ile sınırlıyor (TaskRunQueryParameters.MaxPageSize).
// "Hepsi" seçeneği bu boyutta sayfa sayfa gezerek tüm kayda ulaşır.
const MAX_SERVER_PAGE_SIZE = 200;

// Sonsuz döngüye karşı emniyet freni: 200 × 500 = 100.000 kayıt.
const MAX_PAGES_TO_SWEEP = 500;

const PAGE_SIZE_OPTIONS = [25, 50, 100] as const;

type PageSizeChoice = (typeof PAGE_SIZE_OPTIONS)[number] | 'all';

export const TaskList: React.FC = () => {
  const [search, setSearch] = useState('');
  const [debouncedSearch, setDebouncedSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState<string>('');
  const [kindFilter, setKindFilter] = useState<string>('');
  const [onlyActive, setOnlyActive] = useState(false);
  const [pageSizeChoice, setPageSizeChoice] = useState<PageSizeChoice>(25);
  const [page, setPage] = useState(1);
  const queryClient = useQueryClient();

  // Arama metnini gecikmeli uygula: her tuş vuruşunda "Hepsi" süpürmesi ya da gereksiz API çağrısı tetiklenmesin.
  useEffect(() => {
    const timer = setTimeout(() => {
      setDebouncedSearch(search);
      setPage(1);
      setSelected(new Map());
      filterGenRef.current += 1;
      selectAbortRef.current?.abort();
    }, 250);
    return () => clearTimeout(timer);
  }, [search]);

  // Filtre değiştiğinde sürmekte olan "filtredeki tümünü seç" taramasının eski sonuçları
  // yeni filtreye sızmasın diye nesil sayacı ve iptal denetleyicisi tutulur.
  const filterGenRef = useRef(0);
  const selectAbortRef = useRef<AbortController | null>(null);

  useEffect(() => () => selectAbortRef.current?.abort(), []);

  // Silme geri alınamaz: önce onay iste. Tek satır da toplu seçim de aynı onaydan geçer,
  // o yüzden bekleyen silme her zaman bir dizidir.
  const [pendingDelete, setPendingDelete] = useState<TaskRunSummary[] | null>(null);
  const [actionError, setActionError] = useState<string | null>(null);

  // Çoklu seçim kimlik -> görev eşlemesi olarak tutulur. Yalnızca kimlik yetmez: filtredeki
  // tüm kayıtlar seçilebiliyor ve bunların çoğu henüz ekrana yüklenmemiş olabilir; silme
  // onayında başlığı gösterebilmek için nesnenin kendisi de lazım.
  const [selected, setSelected] = useState<Map<string, TaskRunSummary>>(new Map());
  const [deleteProgress, setDeleteProgress] = useState<{ done: number; total: number } | null>(null);

  // New task modal
  const [isModalOpen, setIsModalOpen] = useState(false);
  const [newTitle, setNewTitle] = useState('');
  const [newKind, setNewKind] = useState<TaskKind>('Build');
  const [newProject, setNewProject] = useState('AI Agent Hub');
  const [isCreating, setIsCreating] = useState(false);

  const loadEverything = pageSizeChoice === 'all';

  const activeFilters = {
    search: debouncedSearch || undefined,
    status: statusFilter || undefined,
    kind: kindFilter || undefined,
    onlyActive: onlyActive || undefined,
  };

  // Filtreye uyan her kaydı toplar. Sunucu tek istekte en fazla 200 satır veriyor,
  // o yüzden "Hepsi" ve "filtredeki tümünü seç" bu süpürmeyi paylaşır.
  const sweepAllPages = async (filters: typeof activeFilters, signal?: AbortSignal) => {
    const items: TaskRunSummary[] = [];

    for (let cursor = 1; cursor <= MAX_PAGES_TO_SWEEP; cursor += 1) {
      if (signal?.aborted) break;
      const result = await api.getTasks(
        {
          page: cursor,
          pageSize: MAX_SERVER_PAGE_SIZE,
          ...filters,
        },
        signal,
      );

      items.push(...result.items);
      if (!result.hasNextPage) break;
    }

    return items;
  };

  const { data, isLoading, isError, isFetching } = useQuery({
    queryKey: ['tasks-list', debouncedSearch, statusFilter, kindFilter, onlyActive, pageSizeChoice, page],
    // Sayfa değişirken tablo boşalıp zıplamasın: yeni sayfa gelene kadar eskisi durur.
    placeholderData: keepPreviousData,
    queryFn: async ({ signal }) => {
      if (!loadEverything) {
        return api.getTasks({ page, pageSize: pageSizeChoice, ...activeFilters }, signal);
      }

      const items = await sweepAllPages(activeFilters, signal);
      return { items, totalCount: items.length, totalPages: 1 };
    },
  });

  const tasks = data?.items ?? [];
  const totalCount = data?.totalCount ?? 0;
  const totalPages = Math.max(1, data?.totalPages ?? 1);

  const rangeStart = totalCount === 0 ? 0 : (page - 1) * (loadEverything ? totalCount : pageSizeChoice) + 1;
  const rangeEnd = Math.min(totalCount, rangeStart + tasks.length - 1);

  const selectedTasks = [...selected.values()];
  const allLoadedSelected = tasks.length > 0 && tasks.every((task) => selected.has(task.id));
  const everythingSelected = totalCount > 0 && selectedTasks.length >= totalCount;

  const resetForFilterChange = () => {
    filterGenRef.current += 1;
    selectAbortRef.current?.abort();
    setSelected(new Map());
    setPage(1);
  };

  // Son sayfadaki kayıtlar silinince o sayfa yok olur; boş tabloda kalmamak için geri sar.
  useEffect(() => {
    if (page > totalPages) setPage(totalPages);
  }, [page, totalPages]);

  // "Hepsi" kutusu üç durumlu: hiçbiri / bir kısmı / hepsi. Kısmi durum yalnızca DOM
  // üzerinden verilebiliyor, JSX niteliği yok.
  const selectAllRef = useRef<HTMLInputElement | null>(null);

  useEffect(() => {
    if (selectAllRef.current) {
      selectAllRef.current.indeterminate = selectedTasks.length > 0 && !allLoadedSelected;
    }
  }, [selectedTasks.length, allLoadedSelected]);

  const toggleOne = (task: TaskRunSummary) => {
    setSelected((previous) => {
      const next = new Map(previous);
      if (next.has(task.id)) next.delete(task.id);
      else next.set(task.id, task);
      return next;
    });
  };

  const toggleAllLoaded = () => {
    setSelected((previous) => {
      const next = new Map(previous);
      if (allLoadedSelected) tasks.forEach((task) => next.delete(task.id));
      else tasks.forEach((task) => next.set(task.id, task));
      return next;
    });
  };

  // Başlıktaki kutu yalnızca açık sayfayı seçer. Filtreye uyan her kaydı — diğer
  // sayfalardakiler dâhil — seçebilmek için kayıtlar baştan sona taranır.
  const selectAllMatching = useMutation({
    mutationFn: async () => {
      selectAbortRef.current?.abort();
      const controller = new AbortController();
      selectAbortRef.current = controller;
      const generation = filterGenRef.current;
      const snapshot = { ...activeFilters };
      const items = await sweepAllPages(snapshot, controller.signal);
      return { items, generation };
    },
    onSuccess: ({ items, generation }) => {
      // Tarama sürerken filtre değiştiyse eski sonuçları yeni filtreye uygulama.
      if (generation !== filterGenRef.current) return;
      setSelected(new Map(items.map((task) => [task.id, task])));
    },
    onError: (err: Error) => {
      if (err.name === 'AbortError') return;
      setActionError(`Tüm kayıtlar seçilemedi: ${err.message}`);
    },
  });

  const refreshLists = () => {
    queryClient.invalidateQueries({ queryKey: ['tasks-list'] });
    queryClient.invalidateQueries({ queryKey: ['dashboard-stats'] });
    queryClient.invalidateQueries({ queryKey: ['dashboard-analytics'] });
    // Görev silinince bildirim kayıtları da gider; geçmiş listesi bayat kalmasın.
    queryClient.invalidateQueries({ queryKey: ['notification-history'] });
  };

  const cancelTask = useMutation({
    mutationFn: (task: TaskRunSummary) => api.cancelTask(task.id, 'Panelden durduruldu'),
    onSuccess: refreshLists,
    onError: (err: Error) => setActionError(`Durdurulamadı: ${err.message}`),
  });

  // Toplu silme. Tek tek silme uçları sıralı çağrılır: API anahtarı başına dakikalık
  // istek sınırı var (varsayılan 300), onlarca kaydı aynı anda göndermek onu tetikler.
  // Bir kaydın hatası kalanları durdurmaz — kısmi başarı raporlanır.
  const deleteTasks = useMutation({
    mutationFn: async (targets: TaskRunSummary[]) => {
      const deleted: string[] = [];
      let failedCount = 0;

      setDeleteProgress({ done: 0, total: targets.length });

      // Yüzlerce kayıt silinirken dakikalık istek sınırına (429) takılmak olağan;
      // bekleyip yeniden denemek yeterli, kullanıcıya hata olarak yansıtmaya gerek yok.
      const deleteOne = async (id: string) => {
        for (let attempt = 0; ; attempt += 1) {
          try {
            await api.deleteTask(id);
            return true;
          } catch (err) {
            // Kayıt zaten yoksa hedefe ulaşılmış demektir; hata sayma.
            if (err instanceof ApiError && err.status === 404) return true;

            if (err instanceof ApiError && err.status === 429 && attempt < 4) {
              await new Promise((resolve) => setTimeout(resolve, 2000 * (attempt + 1)));
              continue;
            }

            return false;
          }
        }
      };

      for (const task of targets) {
        if (await deleteOne(task.id)) deleted.push(task.id);
        else failedCount += 1;

        setDeleteProgress((previous) =>
          previous ? { ...previous, done: previous.done + 1 } : previous);
      }

      return { deleted, failedCount };
    },
    onSuccess: ({ deleted, failedCount }) => {
      setSelected((previous) => {
        const next = new Map(previous);
        deleted.forEach((id) => next.delete(id));
        return next;
      });

      setPendingDelete(null);
      setDeleteProgress(null);

      // Başlık yazılmaz: istem metni hassas veri taşıyabiliyor. Sayı yeter.
      if (failedCount > 0) {
        setActionError(
          `${failedCount} görev silinemedi` +
          (deleted.length > 0 ? ` (${deleted.length} tanesi silindi)` : ''));
      }

      refreshLists();
    },
    onError: (err: Error) => {
      setPendingDelete(null);
      setDeleteProgress(null);
      const detail = err instanceof ApiError && err.detail ? ` — ${err.detail}` : '';
      setActionError(`Silinemedi: ${err.message}${detail}`);
      // Sunucu isteği almış ama yanıt kaybolmuş olabilir; liste tazelensin.
      refreshLists();
    },
  });

  const handleCreateTask = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!newTitle.trim() || isCreating) return;
    setIsCreating(true);
    try {
      await api.createTask({
        title: newTitle.trim(),
        kind: newKind,
        project: newProject,
        agentName: 'web-dashboard',
        status: 'Running',
        // Panelden elle açılan görev için açılış bildirimi gönderilmez; asıl bildirim
        // görev bittiğinde düşer.
        notify: false,
      });
      setIsModalOpen(false);
      setNewTitle('');
      refreshLists();
    } catch (err) {
      alert(`Görev oluşturulamadı: ${err instanceof Error ? err.message : 'Bilinmeyen hata'}`);
    } finally {
      setIsCreating(false);
    }
  };

  return (
    <div className="space-y-6 animate-in fade-in duration-300">
      {/* Page Header */}
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-black text-white tracking-tight">Görevler</h1>
          <p className="text-xs text-slate-400 mt-1">Tüm agent görev süreçleri, durumları ve filtreleme</p>
        </div>

        <div className="flex items-center gap-3">
          <button
            onClick={() => setIsModalOpen(true)}
            className="flex items-center gap-2 px-4 py-2 rounded-xl bg-blue-600 hover:bg-blue-500 text-white text-xs font-semibold shadow-lg shadow-blue-600/25 transition-all"
          >
            <Plus className="w-4 h-4" />
            Yeni Görev Başlat
          </button>
        </div>
      </div>

      {actionError && (
        <div className="p-4 rounded-xl border border-red-500/20 bg-red-500/10 text-red-400 text-xs flex items-center justify-between">
          <span>{actionError}</span>
          <button onClick={() => setActionError(null)} className="text-slate-400 hover:text-white">
            Kapat
          </button>
        </div>
      )}

      {/* Filter Bar */}
      <div className="p-4 rounded-2xl glass-panel flex flex-col md:flex-row gap-4 items-stretch md:items-center justify-between">
        <div className="flex-1 relative">
          <Search className="w-4 h-4 text-slate-400 absolute left-3.5 top-3" />
          <input
            type="text"
            placeholder="Görev adı veya açıklamada ara..."
            value={search}
            // Filtre queryKey'in parçası: değişince sorgu baştan başlar, birikmiş
            // sayfalar düşer. Ayrıca sayfa sıfırlamaya gerek yok.
            onChange={(e) => setSearch(e.target.value)}
            className="w-full pl-10 pr-4 py-2 rounded-xl bg-slate-900/80 border border-slate-800 text-xs text-white placeholder-slate-500 focus:outline-none focus:border-blue-500"
          />
        </div>

        <div className="flex flex-wrap items-center gap-3">
          {/* Status Filter */}
          <select
            value={statusFilter}
            onChange={(e) => {
              setStatusFilter(e.target.value);
              resetForFilterChange();
            }}
            className="px-3 py-2 rounded-xl bg-slate-900/80 border border-slate-800 text-xs text-slate-300 focus:outline-none focus:border-blue-500"
          >
            <option value="">Tüm Durumlar</option>
            <option value="Pending">Sırada</option>
            <option value="Running">Çalışıyor</option>
            <option value="BuildRunning">Derleniyor</option>
            <option value="TestsRunning">Test Ediliyor</option>
            <option value="Waiting">Bekliyor</option>
            <option value="Succeeded">Başarılı</option>
            <option value="Failed">Hatalı</option>
            <option value="TimedOut">Zaman Aşımı</option>
            <option value="Cancelled">İptal Edildi</option>
          </select>

          {/* Kind Filter */}
          <select
            value={kindFilter}
            onChange={(e) => {
              setKindFilter(e.target.value);
              resetForFilterChange();
            }}
            className="px-3 py-2 rounded-xl bg-slate-900/80 border border-slate-800 text-xs text-slate-300 focus:outline-none focus:border-blue-500"
          >
            <option value="">Tüm Türler</option>
            <option value="Build">Build</option>
            <option value="Refactor">Refactor</option>
            <option value="Test">Test</option>
            <option value="BugFix">BugFix</option>
            <option value="CodeGeneration">CodeGeneration</option>
            <option value="Migration">Migration</option>
            <option value="Deployment">Deployment</option>
            <option value="Review">Review</option>
            <option value="Research">Research</option>
            <option value="Other">Other</option>
          </select>

          {/* Sayfa Boyutu */}
          <select
            value={String(pageSizeChoice)}
            onChange={(e) => {
              setPageSizeChoice(e.target.value === 'all' ? 'all' : (Number(e.target.value) as PageSizeChoice));
              setPage(1);
            }}
            title="Bir seferde kaç görev yüklensin"
            className="px-3 py-2 rounded-xl bg-slate-900/80 border border-slate-800 text-xs text-slate-300 focus:outline-none focus:border-blue-500"
          >
            {PAGE_SIZE_OPTIONS.map((size) => (
              <option key={size} value={size}>
                {size} kayıt
              </option>
            ))}
            <option value="all">Hepsi</option>
          </select>

          {/* Only Active Checkbox */}
          <label className="flex items-center gap-2 text-xs text-slate-300 cursor-pointer select-none px-2 py-1.5 rounded-xl hover:bg-slate-800/40">
            <input
              type="checkbox"
              checked={onlyActive}
              onChange={(e) => {
                setOnlyActive(e.target.checked);
                resetForFilterChange();
              }}
              className="rounded bg-slate-900 border-slate-700 text-blue-600 focus:ring-0"
            />
            <span>Sadece Çalışanlar</span>
          </label>
        </div>
      </div>

      {/* Seçim Çubuğu — yalnızca seçim varken görünür, boşken yer kaplamaz. */}
      {selectedTasks.length > 0 && (
        <div className="p-4 rounded-2xl border border-blue-500/30 bg-blue-500/10 flex flex-col sm:flex-row sm:items-center justify-between gap-3">
          <span className="text-xs text-slate-200">
            <strong className="text-white">{selectedTasks.length}</strong> görev seçildi
            <span className="text-slate-400">
              {everythingSelected
                ? ' — filtreye uyan tüm kayıtlar'
                : ` — filtreye uyan ${totalCount} kayıt içinden`}
            </span>
          </span>

          <div className="flex items-center gap-2 text-xs">
            {!everythingSelected && (
              <button
                onClick={() => {
                  setActionError(null);
                  selectAllMatching.mutate();
                }}
                disabled={selectAllMatching.isPending}
                className="px-3 py-2 rounded-xl text-blue-300 hover:text-white hover:bg-blue-500/20 disabled:opacity-50"
              >
                {selectAllMatching.isPending
                  ? 'Seçiliyor...'
                  : `Filtredeki tümünü seç (${totalCount})`}
              </button>
            )}
            <button
              onClick={() => setSelected(new Map())}
              className="px-3 py-2 rounded-xl text-slate-300 hover:text-white hover:bg-slate-800/60"
            >
              Seçimi temizle
            </button>
            <button
              onClick={() => {
                setActionError(null);
                setPendingDelete(selectedTasks);
              }}
              disabled={deleteTasks.isPending}
              className="flex items-center gap-2 px-4 py-2 rounded-xl bg-red-600 hover:bg-red-500 text-white font-semibold shadow-lg shadow-red-600/25 disabled:opacity-50"
            >
              <Trash2 className="w-3.5 h-3.5" />
              Seçilenleri Sil ({selectedTasks.length})
            </button>
          </div>
        </div>
      )}

      {/* Task Table */}
      <div className="p-6 rounded-2xl glass-panel space-y-4">
        {isLoading ? (
          <div className="py-12 flex justify-center items-center text-slate-400 gap-2 text-xs">
            <RefreshCw className="w-4 h-4 animate-spin text-blue-500" /> Yükleniyor...
          </div>
        ) : isError || !data ? (
          <div className="py-12 text-center text-red-400 text-xs">
            Görev listesi çekilemedi.
          </div>
        ) : (
          <>
            <div className="overflow-x-auto">
              <table className="w-full text-left text-xs">
                <thead>
                  <tr className="border-b border-white/10 text-slate-400">
                    <th className="py-3 pl-4 pr-2 w-10">
                      <input
                        ref={selectAllRef}
                        type="checkbox"
                        checked={allLoadedSelected}
                        onChange={toggleAllLoaded}
                        title="Bu sayfadaki görevlerin tümünü seç"
                        aria-label="Bu sayfadaki görevlerin tümünü seç"
                        className="rounded bg-slate-900 border-slate-700 text-blue-600 focus:ring-0 cursor-pointer"
                      />
                    </th>
                    <th className="py-3 px-4 font-semibold">Görev</th>
                    <th className="py-3 px-4 font-semibold">Tür</th>
                    <th className="py-3 px-4 font-semibold">Durum</th>
                    <th className="py-3 px-4 font-semibold">Proje / Dal</th>
                    <th className="py-3 px-4 font-semibold">Süre</th>
                    <th className="py-3 px-4 font-semibold text-right">Tarih</th>
                    <th className="py-3 px-4 font-semibold text-right">İşlem</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-white/5">
                  {tasks.map((task) => (
                    <tr
                      key={task.id}
                      className={`transition-colors group cursor-pointer ${
                        selected.has(task.id) ? 'bg-blue-500/10' : 'hover:bg-slate-800/40'
                      }`}
                    >
                      <td className="py-3.5 pl-4 pr-2">
                        <input
                          type="checkbox"
                          checked={selected.has(task.id)}
                          onChange={() => toggleOne(task)}
                          aria-label={`${task.title} görevini seç`}
                          className="rounded bg-slate-900 border-slate-700 text-blue-600 focus:ring-0 cursor-pointer"
                        />
                      </td>
                      <td className="py-3.5 px-4 font-semibold text-white">
                        <Link to={`/tasks/${task.id}`} className="hover:text-blue-400 transition-colors">
                          {task.title}
                        </Link>
                        {task.errorMessage && (
                          <p className="text-[11px] text-red-400 font-normal truncate max-w-xs mt-0.5">
                            {task.errorMessage}
                          </p>
                        )}
                      </td>
                      <td className="py-3.5 px-4 text-slate-400">
                        <span className="px-2 py-0.5 rounded bg-slate-800 text-[11px] font-medium text-slate-300">
                          {task.kind}
                        </span>
                      </td>
                      <td className="py-3.5 px-4">
                        <StatusBadge status={task.status} interrupted={task.interruptedByUser} />
                      </td>
                      <td className="py-3.5 px-4 text-slate-300 font-mono">
                        {task.project ? `${task.project} (${task.branch || 'main'})` : '-'}
                      </td>
                      <td className="py-3.5 px-4 font-mono text-slate-300">
                        {formatDuration(task.durationMs)}
                      </td>
                      <td className="py-3.5 px-4 text-right text-slate-400">
                        {formatRelativeTime(task.startedAt)}
                      </td>
                      <td className="py-3.5 px-4">
                        <div className="flex items-center justify-end gap-1.5">
                          {!task.isTerminal && (
                            <button
                              onClick={() => cancelTask.mutate(task)}
                              disabled={cancelTask.isPending}
                              title="Görevi durdur"
                              className="p-1.5 rounded-lg text-amber-400 hover:bg-amber-500/10 border border-transparent hover:border-amber-500/20 transition-all disabled:opacity-40"
                            >
                              <Square className="w-3.5 h-3.5" />
                            </button>
                          )}
                          <button
                            onClick={() => {
                              setActionError(null);
                              setPendingDelete([task]);
                            }}
                            title="Görevi sil"
                            className="p-1.5 rounded-lg text-slate-500 hover:text-red-400 hover:bg-red-500/10 border border-transparent hover:border-red-500/20 transition-all"
                          >
                            <Trash2 className="w-3.5 h-3.5" />
                          </button>
                        </div>
                      </td>
                    </tr>
                  ))}
                  {tasks.length === 0 && (
                    <tr>
                      <td colSpan={8} className="py-12 text-center text-slate-500">
                        Filtrelere uygun görev bulunamadı.
                      </td>
                    </tr>
                  )}
                </tbody>
              </table>
            </div>

            {/* Sayfalama */}
            {tasks.length > 0 && (
              <div className="flex flex-col sm:flex-row items-center justify-between gap-3 pt-4 border-t border-white/5 text-xs text-slate-400">
                <span className="flex items-center gap-2">
                  {isFetching && <RefreshCw className="w-3.5 h-3.5 animate-spin text-blue-500" />}
                  {loadEverything ? (
                    <>
                      Tüm kayıtlar — <strong className="text-white">{totalCount}</strong> görev
                    </>
                  ) : (
                    <>
                      <strong className="text-white">{rangeStart}–{rangeEnd}</strong> / {totalCount} görev
                    </>
                  )}
                </span>

                {!loadEverything && totalPages > 1 && (
                  <div className="flex items-center gap-1">
                    <button
                      onClick={() => setPage(1)}
                      disabled={page <= 1}
                      title="İlk sayfa"
                      className="p-1.5 rounded-lg hover:bg-slate-800/60 hover:text-white disabled:opacity-30 disabled:hover:bg-transparent"
                    >
                      <ChevronsLeft className="w-4 h-4" />
                    </button>
                    <button
                      onClick={() => setPage((current) => Math.max(1, current - 1))}
                      disabled={page <= 1}
                      title="Önceki sayfa"
                      className="p-1.5 rounded-lg hover:bg-slate-800/60 hover:text-white disabled:opacity-30 disabled:hover:bg-transparent"
                    >
                      <ChevronLeft className="w-4 h-4" />
                    </button>

                    <span className="px-3 text-slate-300">
                      Sayfa <strong className="text-white">{page}</strong> / {totalPages}
                    </span>

                    <button
                      onClick={() => setPage((current) => Math.min(totalPages, current + 1))}
                      disabled={page >= totalPages}
                      title="Sonraki sayfa"
                      className="p-1.5 rounded-lg hover:bg-slate-800/60 hover:text-white disabled:opacity-30 disabled:hover:bg-transparent"
                    >
                      <ChevronRight className="w-4 h-4" />
                    </button>
                    <button
                      onClick={() => setPage(totalPages)}
                      disabled={page >= totalPages}
                      title="Son sayfa"
                      className="p-1.5 rounded-lg hover:bg-slate-800/60 hover:text-white disabled:opacity-30 disabled:hover:bg-transparent"
                    >
                      <ChevronsRight className="w-4 h-4" />
                    </button>
                  </div>
                )}
              </div>
            )}
          </>
        )}
      </div>

      {/* Silme Onayı — tek satır ve toplu seçim aynı pencereyi kullanır. */}
      {pendingDelete && (
        <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/70 backdrop-blur-sm">
          <div className="relative w-full max-w-md p-6 glass-panel rounded-2xl border border-red-500/20 shadow-2xl space-y-4">
            <div className="flex items-start gap-3">
              <div className="p-2.5 rounded-xl bg-red-500/10 text-red-400 border border-red-500/20 shrink-0">
                <AlertTriangle className="w-5 h-5" />
              </div>
              <div className="space-y-1">
                <h2 className="text-base font-bold text-white">
                  {pendingDelete.length === 1
                    ? 'Görev kalıcı olarak silinsin mi?'
                    : `${pendingDelete.length} görev kalıcı olarak silinsin mi?`}
                </h2>
                {/* Görev başlığı istemin kendisidir; onay penceresinde göstermek istem
                    içeriğini (kimi zaman token, kimlik, müşteri verisi) ekrana döker. */}
                <p className="text-xs text-slate-400">
                  {pendingDelete.length === 1 ? 'Seçilen görev' : 'Seçilen görevler'} ve
                  {pendingDelete.length === 1 ? ' buna' : ' bunlara'} ait tüm log satırları, durum
                  geçmişi ve bildirim kayıtları silinecek. Bu işlem geri alınamaz.
                </p>

                <p className="text-[11px] text-slate-500">
                  Henüz gönderilmemiş bildirimler iptal olur, telefona düşmez. Gönderilmiş
                  olanlar ntfy'dan geri çekilir ve telefondaki kopyaları da silinir — bu
                  özellik eklenmeden önce gönderilmiş eski bildirimler hariç, onları ntfy
                  uygulamasından temizlemeniz gerekir.
                  {pendingDelete.some((task) => !task.isTerminal) &&
                    ' Seçimde hâlâ çalışan görev var — silmek yerine durdurmayı düşünün.'}
                </p>
              </div>
            </div>

            <div className="flex justify-end gap-2 pt-1 text-xs">
              <button
                onClick={() => setPendingDelete(null)}
                disabled={deleteTasks.isPending}
                className="px-4 py-2 text-slate-400 hover:text-white disabled:opacity-40"
              >
                Vazgeç
              </button>
              <button
                onClick={() => deleteTasks.mutate(pendingDelete)}
                disabled={deleteTasks.isPending}
                className="flex items-center gap-2 px-5 py-2 rounded-xl bg-red-600 hover:bg-red-500 text-white font-semibold shadow-lg shadow-red-600/30 disabled:opacity-50"
              >
                <Trash2 className="w-4 h-4" />
                {deleteTasks.isPending
                  ? deleteProgress && deleteProgress.total > 1
                    ? `Siliniyor... (${deleteProgress.done}/${deleteProgress.total})`
                    : 'Siliniyor...'
                  : 'Kalıcı Olarak Sil'}
              </button>
            </div>
          </div>
        </div>
      )}

      {/* New Task Modal */}
      {isModalOpen && (
        <div className="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/70 backdrop-blur-sm">
          <div className="relative w-full max-w-md p-6 glass-panel rounded-2xl border border-white/10 shadow-2xl">
            <button
              onClick={() => setIsModalOpen(false)}
              className="absolute top-4 right-4 text-slate-400 hover:text-white"
            >
              <X className="w-5 h-5" />
            </button>

            <h2 className="text-lg font-bold text-white mb-4">Yeni Manual Görev Aç</h2>

            <form onSubmit={handleCreateTask} className="space-y-4 text-xs">
              <div>
                <label className="block text-slate-300 mb-1">Görev Başlığı</label>
                <input
                  type="text"
                  value={newTitle}
                  onChange={(e) => setNewTitle(e.target.value)}
                  placeholder="Örn: Refactor Auth Service"
                  className="w-full px-3 py-2 rounded-xl bg-slate-900 border border-slate-700 text-white focus:outline-none focus:border-blue-500"
                  required
                />
              </div>

              <div>
                <label className="block text-slate-300 mb-1">Tür</label>
                <select
                  value={newKind}
                  onChange={(e) => setNewKind(e.target.value as TaskKind)}
                  className="w-full px-3 py-2 rounded-xl bg-slate-900 border border-slate-700 text-white focus:outline-none focus:border-blue-500"
                >
                  <option value="Build">Build</option>
                  <option value="Refactor">Refactor</option>
                  <option value="Test">Test</option>
                  <option value="BugFix">BugFix</option>
                  <option value="CodeGeneration">CodeGeneration</option>
                  <option value="Migration">Migration</option>
                  <option value="Deployment">Deployment</option>
                  <option value="Review">Review</option>
                  <option value="Research">Research</option>
                  <option value="Other">Other</option>
                </select>
              </div>

              <div>
                <label className="block text-slate-300 mb-1">Proje</label>
                <input
                  type="text"
                  value={newProject}
                  onChange={(e) => setNewProject(e.target.value)}
                  className="w-full px-3 py-2 rounded-xl bg-slate-900 border border-slate-700 text-white focus:outline-none focus:border-blue-500"
                />
              </div>

              <div className="flex justify-end gap-2 pt-2">
                <button
                  type="button"
                  onClick={() => setIsModalOpen(false)}
                  className="px-4 py-2 text-slate-400 hover:text-white"
                >
                  İptal
                </button>
                <button
                  type="submit"
                  disabled={isCreating}
                  className="flex items-center gap-2 px-5 py-2 rounded-xl bg-blue-600 hover:bg-blue-500 disabled:opacity-60 text-white font-semibold shadow-lg shadow-blue-600/30"
                >
                  <Play className="w-4 h-4" /> {isCreating ? 'Başlatılıyor...' : 'Başlat'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
};
