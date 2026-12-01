import { emptyState, type AppState } from "./types";

type Pending = {
  resolve: (value: Record<string, unknown>) => void;
  reject: (reason: Error) => void;
};

let current = emptyState;
const listeners = new Set<(state: AppState) => void>();
const pending = new Map<number, Pending>();
let nextId = 1;

function emit(state: AppState) {
  current = state;
  listeners.forEach((listener) => listener(state));
}

function handleMessage(event: MessageEvent) {
  const data = event.data as
    | { type: "state"; state: AppState }
    | { type: "result"; id: number; ok: boolean; message?: string; extra?: Record<string, unknown> };
  if (!data || typeof data !== "object") return;
  if (data.type === "state" && data.state) {
    emit(data.state);
    return;
  }
  if (data.type === "result") {
    const waiter = pending.get(data.id);
    if (!waiter) return;
    pending.delete(data.id);
    if (data.ok) waiter.resolve({ message: data.message ?? "", ...(data.extra ?? {}) });
    else waiter.reject(new Error(data.message || "Команда не выполнена"));
  }
}

window.chrome?.webview?.addEventListener("message", handleMessage);

export function subscribe(listener: (state: AppState) => void) {
  listeners.add(listener);
  listener(current);
  return () => {
    listeners.delete(listener);
  };
}

export function getState() {
  return current;
}

export function call(cmd: string, args: Record<string, unknown> = {}) {
  const id = nextId++;
  const webview = window.chrome?.webview;
  if (!webview) return Promise.reject(new Error("Окно ещё не готово"));
  return new Promise<Record<string, unknown>>((resolve, reject) => {
    pending.set(id, { resolve, reject });
    webview.postMessage({ ...args, id, cmd });
    window.setTimeout(() => {
      if (!pending.has(id)) return;
      pending.delete(id);
      reject(new Error("Нет ответа от приложения"));
    }, 90000);
  });
}

