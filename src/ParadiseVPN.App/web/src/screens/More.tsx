import { AppsRoundedIcon, ArticleRoundedIcon, AutoAwesomeRoundedIcon, CardGiftcardRoundedIcon, ContentCopyRoundedIcon, ForumRoundedIcon, LanguageRoundedIcon, LockRoundedIcon, LogoutRoundedIcon, ManageAccountsRoundedIcon, PersonRoundedIcon, PrivacyTipRoundedIcon, RocketLaunchRoundedIcon, SettingsRoundedIcon, SpeedRoundedIcon, SupportAgentRoundedIcon, TelegramIcon } from "../icons";
import { Box, Button, Card, Chip, Dialog, DialogActions, DialogContent, DialogTitle, Stack, Switch, Typography } from "@mui/material";
import { useState } from "react";
import { FragmentationSettings } from "./FragmentationSettings";
import { call } from "../bridge";
import { t } from "../chrome";
import type { AppState, Page } from "../types";
import { ExpandableSettingsRow, SettingsGroup, SettingsRow } from "./shared";

type ExpandedSection = "trial" | "referral" | "statistics" | null;

function formatDuration(seconds: number, english: boolean) {
  const hours = Math.floor(seconds / 3600);
  const minutes = Math.max(1, Math.floor((seconds % 3600) / 60));
  return hours ? `${hours} ${english ? "h" : "ч"} ${minutes} ${english ? "min" : "мин"}` : `${minutes} ${english ? "min" : "мин"}`;
}

function formatBytes(bytes: number) {
  if (bytes < 1024 ** 2) return `${Math.max(0, bytes / 1024).toFixed(1)} KB`;
  if (bytes < 1024 ** 3) return `${(bytes / 1024 ** 2).toFixed(1)} MB`;
  return `${(bytes / 1024 ** 3).toFixed(2)} GB`;
}

export function MoreScreen({ state, open }: { state: AppState; open: (page: Page) => void }) {
  const [expanded, setExpanded] = useState<ExpandedSection>(null);
  const [passwordOpen, setPasswordOpen] = useState(false);
  const toggle = (section: Exclude<ExpandedSection, null>) => setExpanded((current) => current === section ? null : section);

  return (
    <Stack spacing={2.5} sx={{ width: "min(100%, 900px)", mx: "auto" }}>
      <Box>
        <Typography component="h1" variant="h3">{t(state, "Ещё", "More")}</Typography>
        <Typography color="text.secondary">{t(state, "Настройки и возможности", "Settings and features")}</Typography>
      </Box>

      <Card sx={{ p: { xs: 2, md: 2.5 } }}>
        <Stack direction="row" spacing={2} sx={{ alignItems: "center" }}>
          <Box sx={{ width: 56, height: 56, display: "grid", placeItems: "center", borderRadius: "2px", bgcolor: "var(--paradise-surface-highest)", color: "primary.main", flexShrink: 0 }}><PersonRoundedIcon sx={{ fontSize: 28 }} /></Box>
          <Box sx={{ minWidth: 0, flex: 1 }}>
            <Typography variant="h5" sx={{ fontWeight: 720 }}>{state.account.name}</Typography>
            <Typography sx={{ opacity: 0.78 }}>{state.account.email}</Typography>
            <Stack direction="row" spacing={1} useFlexGap sx={{ flexWrap: "wrap", mt: 1 }}><Chip size="small" label={state.account.tariff} /><Chip size="small" label={state.account.status} /></Stack>
          </Box>
          <Button variant="contained" startIcon={<ManageAccountsRoundedIcon />} onClick={() => void call("open", { target: "cabinet" })}>{t(state, "Кабинет", "Cabinet")}</Button>
        </Stack>
      </Card>

      <SettingsGroup title={t(state, "ПРОФИЛЬ И БОНУСЫ", "PROFILE & BONUSES")}>
        {state.account.trial && (
          <ExpandableSettingsRow icon={RocketLaunchRoundedIcon} title={t(state, "Пробный период", "Trial")} subtitle={state.account.trialSummary} expanded={expanded === "trial"} onChange={() => toggle("trial")}>
            <Button fullWidth variant="contained" onClick={() => void call("trial")}>{t(state, "Активировать", "Activate")}</Button>
          </ExpandableSettingsRow>
        )}
        <ExpandableSettingsRow icon={AutoAwesomeRoundedIcon} title={t(state, "Реферальная программа", "Referral program")} subtitle={state.account.referral} expanded={expanded === "referral"} onChange={() => toggle("referral")}>
          <Typography>{state.account.referralMetrics}</Typography>
          <Typography color="text.secondary" sx={{ mt: 1, fontFamily: "var(--paradise-mono)", overflowWrap: "anywhere" }}>{state.account.referralCode}</Typography>
          {state.account.referralLink && <Button startIcon={<ContentCopyRoundedIcon />} sx={{ mt: 1.5 }} onClick={() => void call("copy", { what: "referral" })}>{t(state, "Копировать ссылку", "Copy link")}</Button>}
        </ExpandableSettingsRow>
        <SettingsRow icon={CardGiftcardRoundedIcon} title={t(state, "Подарки", "Gifts")} subtitle={state.account.gifts || t(state, "Подарить подписку или активировать код", "Send a subscription or activate a code")} onClick={() => open("gifts")} />
        <SettingsRow icon={LockRoundedIcon} title={t(state, "Сменить пароль", "Change password")} subtitle={t(state, "Сбросить пароль через письмо", "Reset the password by email")} onClick={() => setPasswordOpen(true)} />
      </SettingsGroup>

      <SettingsGroup title={t(state, "СОЕДИНЕНИЕ И СЕТЬ", "CONNECTION & NETWORK")}>
        <SettingsRow icon={AppsRoundedIcon} title={t(state, "Приложения через VPN", "Apps using VPN")} subtitle={state.settings.routingSummary} onClick={() => open("app-routing")} />
        <SettingsRow icon={LanguageRoundedIcon} title={t(state, "Сайты через VPN", "Sites using VPN")} subtitle={state.settings.domainsSummary} onClick={() => open("domain-routing")} />
        <SettingsRow
          icon={PrivacyTipRoundedIcon}
          title={t(state, "Блокировать рекламу и трекеры", "Block ads and trackers")}
          subtitle={t(state, "Применится при следующем подключении", "Applies on the next connection")}
          trailing={<Switch checked={state.settings.blockAdsAndTrackers} onChange={(_, enabled) => void call("blockAdsAndTrackers", { enabled })} slotProps={{ input: { "aria-label": t(state, "Блокировать рекламу и трекеры", "Block ads and trackers") } }} />}
        />
        <FragmentationSettings state={state} />
        <SettingsRow icon={SettingsRoundedIcon} title={t(state, "Настройки приложения", "App settings")} subtitle={t(state, "Синхронизация, язык и автозапуск", "Sync, language and startup")} onClick={() => open("settings")} />
      </SettingsGroup>

      <SettingsGroup title={t(state, "СТАТИСТИКА", "STATISTICS")}>
        <ExpandableSettingsRow icon={SpeedRoundedIcon} title={t(state, "Статистика VPN", "VPN statistics")} subtitle={state.settings.session} expanded={expanded === "statistics"} onChange={() => toggle("statistics")}>
          <Stack spacing={1}>
            {state.sessionHistory.map((entry) => (
              <Stack key={`${entry.startedAt}-${entry.location}`} direction="row" spacing={1.5} sx={{ p: 1.4, alignItems: "center", borderRadius: "2px", bgcolor: "var(--paradise-surface-high)" }}>
                <Box sx={{ minWidth: 0, flex: 1 }}><Typography sx={{ fontWeight: 650 }}>{entry.location}</Typography><Typography variant="caption" color="text.secondary">{new Date(entry.startedAt).toLocaleString(state.english ? "en-US" : "ru-RU")}</Typography></Box>
                <Box sx={{ textAlign: "right" }}><Typography variant="body2">{formatDuration(entry.durationSeconds, state.english)}</Typography><Typography variant="caption" color="text.secondary">↓ {formatBytes(entry.downloadedBytes)} · ↑ {formatBytes(entry.uploadedBytes)}</Typography></Box>
              </Stack>
            ))}
            {!state.sessionHistory.length && <Typography color="text.secondary" sx={{ py: 1 }}>{t(state, "История появится после первого завершённого подключения.", "History appears after your first completed connection.")}</Typography>}
          </Stack>
        </ExpandableSettingsRow>
      </SettingsGroup>

      <SettingsGroup title={t(state, "ПОМОЩЬ И ИНФОРМАЦИЯ", "HELP & INFO")}>
        <SettingsRow icon={SupportAgentRoundedIcon} title={t(state, "Поддержка", "Support")} subtitle={state.account.tickets} onClick={() => open("support")} />
        <SettingsRow icon={TelegramIcon} title={t(state, "Новости и розыгрыши", "News and giveaways")} subtitle="@para_dise_vpn" onClick={() => void call("open", { target: "news" })} />
        <SettingsRow icon={ForumRoundedIcon} title="Paradise VPN Bot" subtitle="@paradise_vpn_bot" onClick={() => void call("open", { target: "bot" })} />
        <SettingsRow icon={PrivacyTipRoundedIcon} title={t(state, "Политика конфиденциальности", "Privacy policy")} onClick={() => void call("open", { target: "privacy" })} />
        <SettingsRow icon={ArticleRoundedIcon} title={t(state, "Условия использования", "Terms of use")} onClick={() => void call("open", { target: "terms" })} />
      </SettingsGroup>

      <Button color="error" variant="outlined" startIcon={<LogoutRoundedIcon />} onClick={() => void call("logout")} sx={{ alignSelf: "flex-start" }}>{t(state, "Выйти из аккаунта", "Sign out")}</Button>

      <Dialog open={passwordOpen} onClose={() => setPasswordOpen(false)} fullWidth maxWidth="xs" aria-labelledby="change-password-title">
        <DialogTitle id="change-password-title">{t(state, "Сменить пароль", "Change password")}</DialogTitle>
        <DialogContent>
          <Typography color="text.secondary">
            {state.account.email
              ? t(state, `Мы отправим письмо на ${state.account.email} со ссылкой для смены пароля.`, `We will send an email to ${state.account.email} with a link to change your password.`)
              : t(state, "У аккаунта нет email для сброса пароля.", "This account has no email for a password reset.")}
          </Typography>
          <Typography variant="body2" color="text.secondary" sx={{ mt: 1.5 }}>
            {t(state, "После смены пароля нужно будет войти заново.", "You will need to sign in again after changing your password.")}
          </Typography>
        </DialogContent>
        <DialogActions sx={{ px: 3, pb: 2.5 }}>
          <Button onClick={() => setPasswordOpen(false)}>{t(state, "Отмена", "Cancel")}</Button>
          <Button
            variant="contained"
            disabled={!state.account.email || state.busy}
            onClick={() => {
              void call("forgotPassword", { email: state.account.email });
              setPasswordOpen(false);
            }}
          >
            {t(state, "Отправить письмо", "Send email")}
          </Button>
        </DialogActions>
      </Dialog>
    </Stack>
  );
}
