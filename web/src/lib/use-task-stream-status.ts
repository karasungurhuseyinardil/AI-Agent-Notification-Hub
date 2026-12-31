import { createContext, useContext } from 'react';

/**
 * Canlı akışın durumu. Bağlantı tek yerden açılır (Layout) ve durumu buradan okunur;
 * her sayfa kendi akışını açsaydı sunucuda sekme başına birden fazla açık bağlantı olurdu.
 */
export const TaskStreamContext = createContext<{ isLive: boolean }>({ isLive: false });

/** Canlı akış açık mı. Sayfalar yoklama aralığını buna göre gevşetiyor. */
export function useTaskStreamStatus(): { isLive: boolean } {
  return useContext(TaskStreamContext);
}
