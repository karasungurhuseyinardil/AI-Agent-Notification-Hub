import React from 'react';
import { useTaskStream } from './use-task-stream';
import { TaskStreamContext } from './use-task-stream-status';

export const TaskStreamProvider: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  const status = useTaskStream();

  return <TaskStreamContext.Provider value={status}>{children}</TaskStreamContext.Provider>;
};
