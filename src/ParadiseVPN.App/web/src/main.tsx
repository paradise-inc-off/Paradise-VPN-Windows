import { CssBaseline, ThemeProvider } from "@mui/material";
import { useEffect, useMemo, useState } from "react";
import { createRoot } from "react-dom/client";
import { App } from "./App";
import { UpdateNotice } from "./UpdateNotice";
import { subscribe } from "./bridge";
import "./styles.css";
import { createParadiseTheme } from "./theme";
import { emptyState, type AppState } from "./types";

function Root() {
  const [state, setState] = useState<AppState>(emptyState);
  useEffect(() => subscribe(setState), []);
  useEffect(() => {
    const block = (event: Event) => event.preventDefault();
    const blockKeys = (event: KeyboardEvent) => {
      const key = event.key.toLowerCase();
      const target = event.target as HTMLElement | null;
      const editing = target?.tagName === "INPUT" || target?.tagName === "TEXTAREA" || target?.isContentEditable;
      if (!editing && event.ctrlKey && key === "a") event.preventDefault();
      if (event.key === "F5" || event.key === "F12" || (event.ctrlKey && ["r", "u", "p", "s", "f"].includes(key)) || (event.ctrlKey && event.shiftKey && ["i", "j", "c"].includes(key)))
        event.preventDefault();
    };
    document.addEventListener("contextmenu", block);
    document.addEventListener("dragstart", block);
    document.addEventListener("keydown", blockKeys);
    return () => {
      document.removeEventListener("contextmenu", block);
      document.removeEventListener("dragstart", block);
      document.removeEventListener("keydown", blockKeys);
    };
  }, []);
  const theme = useMemo(
    () => createParadiseTheme(state.dark, state.useSystemAccent ? state.systemAccent : undefined),
    [state.dark, state.useSystemAccent, state.systemAccent],
  );
  useEffect(() => {
    document.documentElement.lang = state.english ? "en" : "ru";
    document.documentElement.style.colorScheme = state.dark ? "dark" : "light";
    document.documentElement.dataset.startTheme = state.dark ? "dark" : "light";
  }, [state.dark, state.english]);
  return (
    <ThemeProvider theme={theme}>
      <CssBaseline />
      <App state={state} />
      <UpdateNotice state={state} />
    </ThemeProvider>
  );
}

createRoot(document.getElementById("root")!).render(<Root />);
