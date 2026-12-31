import { AppsRoundedIcon, SearchRoundedIcon, SyncRoundedIcon } from "../icons";
import { Box, Button, Card, Checkbox, Chip, InputAdornment, Stack, Switch, TextField, ToggleButton, ToggleButtonGroup, Typography } from "@mui/material";
import { useMemo, useState } from "react";
import { call } from "../bridge";
import { t } from "../chrome";
import type { AppState } from "../types";
import { DetailHeader } from "./shared";

export function AppRoutingScreen({ state, onBack }: { state: AppState; onBack: () => void }) {
  const [query, setQuery] = useState("");
  const apps = useMemo(
    () => state.settings.apps.filter((app) => `${app.name} ${app.path}`.toLowerCase().includes(query.toLowerCase())),
    [query, state.settings.apps],
  );
  const selectedCount = state.settings.apps.filter((app) => app.selected).length;

  return (
    <Stack spacing={2.5}>
      <DetailHeader
        title={t(state, "Приложения через VPN", "Apps using VPN")}
        subtitle={t(state, "Раздельная маршрутизация для программ Windows", "Split tunneling for Windows apps")}
        backLabel={t(state, "Назад в раздел «Ещё»", "Back to More")}
        onBack={onBack}
      />
      <Card sx={{ p: 2.5 }}>
        <Stack direction="row" spacing={2} sx={{ alignItems: "center" }}>
          <Box sx={{ width: 54, height: 54, display: "grid", placeItems: "center", borderRadius: "2px", bgcolor: "var(--paradise-primary-container)", color: "primary.main" }}>
            <AppsRoundedIcon />
          </Box>
          <Box sx={{ flex: 1 }}>
            <Typography variant="h6">{t(state, "Раздельная маршрутизация", "Split tunneling")}</Typography>
            <Typography variant="body2" color="text.secondary">{state.settings.routingSummary}</Typography>
          </Box>
          <Switch checked={state.settings.routing} onChange={(_, checked) => void call("routing", { enabled: checked })} slotProps={{ input: { "aria-label": t(state, "Раздельная маршрутизация", "Split tunneling") } }} />
        </Stack>
      </Card>

      <Card sx={{ p: 2.5, opacity: state.settings.routing ? 1 : 0.62 }}>
        <Stack direction={{ xs: "column", md: "row" }} spacing={1.5} sx={{ alignItems: { md: "center" } }}>
          <ToggleButtonGroup
            exclusive
            disabled={!state.settings.routing}
            aria-label={t(state, "Режим маршрутизации", "Routing mode")}
            value={state.settings.routingMode}
            onChange={(_, mode: number | null) => { if (mode !== null) void call("routingMode", { mode }); }}
          >
            <ToggleButton value={0}>{t(state, "Белый список", "Allow list")}</ToggleButton>
            <ToggleButton value={1}>{t(state, "Чёрный список", "Block list")}</ToggleButton>
          </ToggleButtonGroup>
          <Chip label={t(state, `Выбрано: ${selectedCount}`, `Selected: ${selectedCount}`)} color={selectedCount ? "primary" : "default"} />
          <Box sx={{ flex: 1 }} />
          <Button startIcon={<SyncRoundedIcon />} onClick={() => void call("refreshApps")} disabled={!state.settings.routing}>{t(state, "Обновить список", "Refresh list")}</Button>
        </Stack>
        <Typography variant="body2" color="text.secondary" sx={{ mt: 1.5 }}>
          {t(state, "Правила сайтов имеют приоритет над приложениями. Пустой список не меняет маршруты.", "Site rules take priority over apps. An empty list does not change routes.")}
        </Typography>
        <TextField
          value={query}
          onChange={(event) => setQuery(event.target.value)}
          disabled={!state.settings.routing}
          placeholder={t(state, "Найти приложение или путь", "Find an app or path")}
          sx={{ mt: 2 }}
          slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchRoundedIcon /></InputAdornment> } }}
        />
        <Stack sx={{ mt: 1.5, maxHeight: "min(52vh, 520px)", overflow: "auto", borderRadius: "2px", border: "1px solid", borderColor: "divider" }}>
          {apps.map((app) => (
            <Stack key={app.path} direction="row" spacing={1.5} sx={{ alignItems: "center", px: 1.5, py: 1, borderBottom: "1px solid", borderColor: "divider", "&:last-child": { borderBottom: 0 } }}>
              <Checkbox disabled={!state.settings.routing} checked={app.selected} onChange={(_, checked) => void call("appSelected", { path: app.path, selected: checked })} slotProps={{ input: { "aria-label": app.name } }} />
              <Box sx={{ minWidth: 0 }}>
                <Typography sx={{ fontWeight: 650 }}>{app.name}</Typography>
                <Typography variant="caption" color="text.secondary" sx={{ wordBreak: "break-all" }}>{app.path}</Typography>
              </Box>
            </Stack>
          ))}
          {!apps.length && <Typography color="text.secondary" sx={{ p: 3, textAlign: "center" }}>{t(state, "Приложения не найдены", "No apps found")}</Typography>}
        </Stack>
        {state.connection.connected ? (
          <Button sx={{ mt: 1.5 }} disabled={state.busy || state.connection.transitioning} onClick={() => void call("applyRouting")}>
            {t(state, "Применить и переподключить", "Apply and reconnect")}
          </Button>
        ) : (
          <Typography variant="body2" color="text.secondary" sx={{ mt: 1.5 }}>
            {t(state, "Изменения применятся при следующем подключении к VPN.", "Changes apply on the next VPN connection.")}
          </Typography>
        )}
      </Card>
    </Stack>
  );
}
