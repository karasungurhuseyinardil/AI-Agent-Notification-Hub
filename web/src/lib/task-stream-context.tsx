import React, { createContext, useContext } from 'react';
import { useTaskStream } from './use-task-stream';

/**
 * Canlı akışın durumu. Bağlantı tek yerden açılır (Layout) ve durumu buradan okunur;
 * her sayfa kendi akışını açsaydı sunucuda sekme başına birden fazla açık bağlantı olurdu.
 */
const TaskStreamContext = createContext<{ isLive: boolean }>({ isLive: false });

export const TaskStreamProvider: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const status = useTaskStream();

  return <TaskStreamContext.Provider value={status}>{children}</TaskStreamContext.Provider>;
};

/** Canlı akış açık mı. Sayfalar yoklama aralığını buna göre gevşetiyor. */
export function useTaskStreamStatus(): { isLive: boolean } {
  return useContext(TaskStreamContext);
}
