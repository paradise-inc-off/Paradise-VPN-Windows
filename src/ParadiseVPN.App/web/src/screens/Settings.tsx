import { BugReportRoundedIcon, ColorLensRoundedIcon, FolderOpenRoundedIcon, LanguageRoundedIcon, PowerSettingsNewRoundedIcon, ScheduleRoundedIcon, SealIcon, SyncRoundedIcon, SystemUpdateRoundedIcon } from "../icons";
import { Box, Button, MenuItem, Stack, Switch, TextField, Typography } from "@mui/material";
import { call } from "../bridge";
import { t } from "../chrome";
import type { AppState } from "../types";
import { DetailHeader, SettingsGroup, SettingsRow } from "./shared";

const refreshOptions = [
  { hours: 0, ru: "Выключено", en: "Off" },
  { hours: 5, ru: "Каждые 5 минут", en: "Every 5 minutes" },
  { hours: 15, ru: "Каждые 15 минут", en: "Every 15 minutes" },
  { hours: 60, ru: "Каждый час", en: "Every hour" },
];

export function SettingsScreen({ state, onBack }: { state: AppState; onBack: () => void }) {
  return (
    <Stack spacing={2.5}>
      <DetailHeader title={t(state, "Настройки приложения", "App settings")} subtitle={t(state, "Внешний вид, запуск и конфигурация", "Appearance, startup and configuration")} backLabel={t(state, "Назад в раздел «Ещё»", "Back to More")} onBack={onBack} />
      <Box sx={{ display: "grid", gridTemplateColumns: { xs: "1fr", md: "repeat(2, minmax(0, 1fr))" }, columnGap: 2.5, rowGap: 2.5, alignItems: "start" }}>
        <SettingsGroup title={t(state, "ИНТЕРФЕЙС", "INTERFACE")}>
          <SettingsRow icon={ColorLensRoundedIcon} title={t(state, "Акцент Windows", "Windows accent color")} subtitle={t(state, "Использовать системный акцент", "Use the system accent color")} trailing={<Switch checked={state.useSystemAccent} onChange={(_, checked) => void call("systemAccent", { enabled: checked })} slotProps={{ input: { "aria-label": t(state, "Акцент Windows", "Windows accent color") } }} />} />
          <SettingsRow icon={LanguageRoundedIcon} title={t(state, "Язык", "Language")} trailing={<TextField select size="small" value={state.english ? "en-US" : "ru-RU"} onChange={(event) => void call("language", { tag: event.target.value })} sx={{ width: 160 }}><MenuItem value="ru-RU">Русский</MenuItem><MenuItem value="en-US">English</MenuItem></TextField>} />
        </SettingsGroup>
        <SettingsGroup title={t(state, "КОНФИГУРАЦИЯ ПОДПИСКИ", "SUBSCRIPTION CONFIGURATION")}>
          <SettingsRow icon={SyncRoundedIcon} title={t(state, "Обновлять при запуске", "Refresh on launch")} subtitle={t(state, "Проверять новые локации при открытии", "Check for new locations when the app opens")} trailing={<Switch checked={state.settings.refreshOnLaunch} onChange={(_, checked) => void call("refreshOnLaunch", { enabled: checked })} slotProps={{ input: { "aria-label": t(state, "Обновлять при запуске", "Refresh on launch") } }} />} />
          <SettingsRow icon={ScheduleRoundedIcon} title={t(state, "Фоновая синхронизация", "Background sync")} subtitle={t(state, "Как часто проверять подписку", "How often to check the subscription")} trailing={<TextField select size="small" value={state.settings.refreshHours} onChange={(event) => void call("refreshHours", { hours: Number(event.target.value) })} sx={{ width: 160 }}>{refreshOptions.map((option) => <MenuItem key={option.hours} value={option.hours}>{t(state, option.ru, option.en)}</MenuItem>)}</TextField>} />
        </SettingsGroup>
        <SettingsGroup title={t(state, "WINDOWS", "WINDOWS")}>
          <SettingsRow icon={PowerSettingsNewRoundedIcon} title={t(state, "Запускать вместе с Windows", "Start with Windows")} subtitle={t(state, "Подготовить VPN сразу после входа", "Prepare VPN right after sign-in")} trailing={<Switch checked={state.settings.autoStart} onChange={(_, checked) => void call("autoStart", { enabled: checked })} slotProps={{ input: { "aria-label": t(state, "Автозапуск", "Start with Windows") } }} />} />
        </SettingsGroup>
        <SettingsGroup title={t(state, "ОБНОВЛЕНИЕ ДАННЫХ", "DATA REFRESH")}>
          <SettingsRow icon={SystemUpdateRoundedIcon} title={t(state, "Обновить сейчас", "Refresh now")} subtitle={`${state.settings.configRefresh}\n${state.settings.accountRefresh}`} trailing={<Button onClick={() => void call("refresh")}>{t(state, "Обновить", "Refresh")}</Button>} />
        </SettingsGroup>
      </Box>
      <SettingsGroup title={t(state, "ДИАГНОСТИКА И ОБНОВЛЕНИЯ", "DIAGNOSTICS & UPDATES")}>
        <SettingsRow icon={BugReportRoundedIcon} title={t(state, "Проверка системы", "System diagnostics")} subtitle={state.settings.diagnostics} trailing={<Button onClick={() => void call("diagnostics")}>{t(state, "Проверить", "Run")}</Button>} />
        <SettingsRow icon={FolderOpenRoundedIcon} title={t(state, "Журнал приложения", "Application logs")} subtitle={t(state, "Открыть папку с диагностикой", "Open diagnostics folder")} onClick={() => void call("openLogs")} />
        <SettingsRow icon={SystemUpdateRoundedIcon} title={t(state, "Проверка обновлений", "Check for updates")} subtitle={state.settings.autoUpdates ? t(state, "При запуске и каждые 6 часов", "On launch and every 6 hours") : t(state, "Отключено", "Disabled")} trailing={<Switch checked={state.settings.autoUpdates} onChange={(_, checked) => void call("autoUpdates", { enabled: checked })} slotProps={{ input: { "aria-label": t(state, "Проверка обновлений", "Check for updates") } }} />} />
        <SettingsRow icon={SealIcon} title={state.settings.version} subtitle={`${state.settings.runtime}${state.settings.update ? ` · ${state.settings.latest}` : ""}`} trailing={<Button disabled={state.settings.checking} variant={state.settings.update ? "contained" : "text"} onClick={() => void call(state.settings.update ? "showUpdate" : "checkUpdates")}>{state.settings.checking ? "…" : state.settings.update ? t(state, "Подробнее", "View update") : t(state, "Проверить", "Check")}</Button>} />
      </SettingsGroup>
      <Typography variant="body2" color="text.secondary" sx={{ fontFamily: "var(--paradise-mono)", px: 1 }}>{state.settings.hwid}</Typography>
    </Stack>
  );
}
