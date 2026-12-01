import { Alert, Button, Dialog, DialogActions, DialogContent, DialogTitle, Snackbar, Typography } from "@mui/material";
import { useEffect, useState } from "react";
import { call } from "./bridge";
import { t } from "./chrome";
import type { AppState } from "./types";

export function UpdateNotice({ state }: { state: AppState }) {
  const { update, updatePrompt, updateNotice, latest, notes, canDownload } = state.settings;
  const [dismissed, setDismissed] = useState(0);
  const [statusOpen, setStatusOpen] = useState(false);
  const [opening, setOpening] = useState(false);
  const [error, setError] = useState("");
  const open = state.screen !== "splash" && update && updatePrompt > dismissed;

  useEffect(() => setStatusOpen(Boolean(updateNotice)), [updateNotice]);
  useEffect(() => setError(""), [updatePrompt]);
  const dismiss = () => setDismissed(updatePrompt);

  async function openDownload() {
    setOpening(true);
    setError("");
    try {
      await call("openUpdate");
      dismiss();
    } catch {
      setError(t(state, "Не удалось открыть ссылку на обновление.", "Could not open the update link."));
    } finally {
      setOpening(false);
    }
  }

  return <>
    <Snackbar
      open={statusOpen}
      message={updateNotice}
      autoHideDuration={4500}
      onClose={(_, reason) => { if (reason !== "clickaway") setStatusOpen(false); }}
    />
    <Dialog open={open} onClose={dismiss} fullWidth maxWidth="sm" aria-labelledby="update-title">
      <DialogTitle id="update-title">{t(state, `Доступна версия ${latest}`, `Version ${latest} is available`)}</DialogTitle>
      <DialogContent>
        <Typography color="text.secondary" sx={{ whiteSpace: "pre-wrap", overflowWrap: "anywhere" }}>
          {notes.trim() || t(state, "Подробности на странице релиза Paradise VPN.", "See the Paradise VPN release page for details.")}
        </Typography>
        {error && <Alert severity="error" sx={{ mt: 2 }}>{error}</Alert>}
      </DialogContent>
      <DialogActions sx={{ px: 3, pb: 2.5 }}>
        <Button onClick={dismiss}>{t(state, "Позже", "Later")}</Button>
        <Button variant="contained" onClick={() => void openDownload()} disabled={opening}>
          {canDownload ? t(state, "Скачать", "Download") : t(state, "Страница релиза", "Release page")}
        </Button>
      </DialogActions>
    </Dialog>
  </>;
}
