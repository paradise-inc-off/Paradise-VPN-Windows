import { Button, Dialog, DialogActions, DialogContent, DialogTitle, MenuItem, Stack, Switch, TextField } from "@mui/material";
import { useState } from "react";
import { call } from "../bridge";
import { t } from "../chrome";
import { SettingsRoundedIcon } from "../icons";
import type { AppState } from "../types";
import { SettingsRow } from "./shared";

function validRange(value: string, min: number, max: number) {
  const match = /^([0-9]{1,4})(?:-([0-9]{1,4}))?$/.exec(value.trim());
  if (!match) return false;
  const first = Number(match[1]);
  const last = Number(match[2] ?? match[1]);
  return first >= min && first <= last && last <= max;
}

export function FragmentationSettings({ state }: { state: AppState }) {
  const current = state.settings.fragmentation;
  const [draft, setDraft] = useState<typeof current | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const title = t(state, "Фрагментирование", "Fragmentation");
  const valid = draft && validRange(draft.length, 1, 1500) && validRange(draft.interval, 0, 1000);

  async function save(values: typeof current) {
    setBusy(true);
    setError("");
    try {
      await call("fragmentation", values);
      setDraft(null);
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : String(reason));
    } finally {
      setBusy(false);
    }
  }

  return <>
    <SettingsRow
      icon={SettingsRoundedIcon}
      title={title}
      subtitle={error && !draft ? error : t(state, "Для TLS и REALITY через TCP. После переподключения.", "For TLS and REALITY over TCP. Reconnect to apply.")}
      trailing={
        <Stack direction="row" sx={{ alignItems: "center" }}>
          <Button size="small" disabled={busy} onClick={() => { setError(""); setDraft({ ...current }); }}>
            {t(state, "Параметры", "Options")}
          </Button>
          <Switch checked={current.enabled} disabled={busy}
            onChange={(_, enabled) => void save({ ...current, enabled })}
            slotProps={{ input: { "aria-label": title } }} />
        </Stack>
      }
    />
    {draft && <Dialog open onClose={() => { if (!busy) setDraft(null); }} fullWidth maxWidth="xs">
      <DialogTitle>{title}</DialogTitle>
      <DialogContent>
        <Stack spacing={2} sx={{ pt: 1 }}>
          <TextField select label={t(state, "Пакеты", "Packets")} value={draft.packets}
            onChange={(event) => setDraft({ ...draft, packets: event.target.value })}>
            <MenuItem value="tlshello">TLS ClientHello</MenuItem>
            <MenuItem value="1-3">{t(state, "Первые три записи", "First three writes")}</MenuItem>
          </TextField>
          <TextField label={t(state, "Длина, байты", "Length, bytes")} value={draft.length}
            error={!validRange(draft.length, 1, 1500)}
            helperText={t(state, "Число или диапазон от 1 до 1500", "Number or range from 1 to 1500")}
            onChange={(event) => setDraft({ ...draft, length: event.target.value })} />
          <TextField label={t(state, "Интервал, мс", "Interval, ms")} value={draft.interval}
            error={!validRange(draft.interval, 0, 1000)}
            helperText={t(state, "Число или диапазон от 0 до 1000", "Number or range from 0 to 1000")}
            onChange={(event) => setDraft({ ...draft, interval: event.target.value })} />
          {error && <span role="alert">{error}</span>}
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button disabled={busy} onClick={() => setDraft(null)}>{t(state, "Отмена", "Cancel")}</Button>
        <Button disabled={busy || !valid} variant="contained"
          onClick={() => void save(draft)}>{t(state, "Сохранить", "Save")}</Button>
      </DialogActions>
    </Dialog>}
  </>;
}
