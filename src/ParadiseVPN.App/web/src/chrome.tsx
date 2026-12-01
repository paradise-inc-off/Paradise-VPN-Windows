import type { AppState } from "./types";

export function t(state: AppState, russian: string, english: string) {
  return state.english ? english : russian;
}
