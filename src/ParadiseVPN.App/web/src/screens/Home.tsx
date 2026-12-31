import {
  AppsRoundedIcon, ChevronRightRoundedIcon, DevicesRoundedIcon, ErrorOutlineRoundedIcon,
  LockRoundedIcon, PowerSettingsNewRoundedIcon, PublicRoundedIcon, ScheduleRoundedIcon, WorkspacePremiumRoundedIcon,
} from "../icons";
import { Box, Button, ButtonBase, Card, Chip, Stack, ToggleButton, ToggleButtonGroup, Typography } from "@mui/material";
import { BrandMark } from "../brand";
import { call } from "../bridge";
import { t } from "../chrome";
import { LocationMark } from "../flag";
import type { AppState, Page } from "../types";

export function HomeScreen({ state, open }: { state: AppState; open: (page: Page) => void }) {
  const { account, connection, location, settings } = state;
  const connecting = connection.state === "Connecting";
  const disconnecting = connection.state === "Disconnecting";
  const connectionError = connection.state === "Error";
  const accessBlocked = Boolean(connection.blockedReason) && !connecting && !connection.connected && !disconnecting;
  const status = accessBlocked ? t(state, "VPN недоступен", "VPN unavailable")
    : connectionError ? t(state, "Ошибка подключения", "Connection error")
    : connection.badge;
  const detail = accessBlocked ? connection.blockedReason
    : connecting || disconnecting || connectionError ? connection.subtitle : "";
  const openSubscription = () => open("subscription");
  const subscriptionLabel = t(state, "Открыть подписку", "Open subscription");
  const selectedApps = settings.routing ? settings.appsSelectedCount : 0;
  const selectedSites = settings.domainsEnabled ? settings.domains.length : 0;

  return (
    <Box className="home-layout">
      <Card component="section" sx={{ p: 2.5 }}>
        <Stack spacing={1.5}>
          <Stack direction="row" spacing={1.5} sx={{ alignItems: "center" }}>
            <WorkspacePremiumRoundedIcon color="var(--paradise-accent)" />
            <Box sx={{ flex: 1, minWidth: 0 }}>
              <Typography component="h2" variant="h6">{t(state, "Подписка", "Subscription")}</Typography>
              <Typography variant="body2" color="text.secondary">
                {account.hasSubscription ? account.time : t(state, "Нет активной подписки", "No active subscription")}
              </Typography>
            </Box>
            {account.active && (
              <Typography variant="caption" color="success.main" className="home-plan-active">
                {t(state, "Активна", "Active")}
              </Typography>
            )}
          </Stack>
          <Stack direction="row" spacing={1} sx={{ alignItems: "center", color: "text.secondary" }}>
            <DevicesRoundedIcon fontSize="small" />
            <Typography variant="body2">{account.devices}</Typography>
          </Stack>
          <Button variant="outlined" fullWidth onClick={openSubscription}>{subscriptionLabel}</Button>
        </Stack>
      </Card>

      <Card component="section" sx={{ p: { xs: 2, sm: 2.5 } }}>
        <Stack spacing={1.5}>
          <Box role="status" aria-live="polite" aria-atomic="true" className="connection-status">
            {accessBlocked || connectionError ? (
              <Box className="connection-status-icon" data-error={!accessBlocked} aria-hidden="true">
                {accessBlocked ? <LockRoundedIcon sx={{ fontSize: 24 }} /> : <ErrorOutlineRoundedIcon sx={{ fontSize: 24 }} />}
              </Box>
            ) : (
              <Box className="connection-logo" data-phase={connection.state}>
                <BrandMark size={128} />
              </Box>
            )}
            <Box key={status} className="connection-copy">
              <Typography component="h1" variant="h2">{status}</Typography>
              {detail && (
                <Typography color={connectionError && !accessBlocked ? "error.main" : accessBlocked || connecting ? "warning.main" : "text.secondary"}
                  variant="body2" sx={{ mt: 1 }}>
                  {detail}
                </Typography>
              )}
            </Box>
          </Box>

          {connection.canConnect && (
            <ButtonBase onClick={() => open("locations")} className="location-link">
              <LocationMark location={location} />
              <Box sx={{ flex: 1, minWidth: 0, overflowWrap: "anywhere" }}>
                <Typography variant="body2" color="text.secondary">{t(state, "Локация", "Location")}</Typography>
                <Typography sx={{ fontWeight: 700 }}>{location.name}</Typography>
                {location.subtitle && <Typography variant="body2" color="text.secondary">{location.subtitle}</Typography>}
              </Box>
              <ChevronRightRoundedIcon color="action" />
            </ButtonBase>
          )}

          <Button
            className="home-vpn-button"
            data-connected={connection.connected}
            variant="contained"
            fullWidth
            startIcon={accessBlocked ? <WorkspacePremiumRoundedIcon /> : <PowerSettingsNewRoundedIcon />}
            disabled={disconnecting || (!accessBlocked && !connecting && !connection.connected && (state.busy || !connection.canConnect))}
            onClick={accessBlocked ? openSubscription : () => void call("toggle")}
          >
            {accessBlocked ? subscriptionLabel : connection.action}
          </Button>
          <Stack direction="row" spacing={1.5} useFlexGap sx={{ alignItems: "center", flexWrap: "wrap" }}>
            <ToggleButtonGroup exclusive size="small"
              aria-label={t(state, "Режим подключения", "Connection mode")}
              value={connection.tun ? "tun" : "proxy"}
              disabled={connection.transitioning || connection.connected}
              onChange={(_, value: string | null) => { if (value) void call("mode", { mode: value }); }}
            >
              <ToggleButton value="tun">TUN</ToggleButton>
              <ToggleButton value="proxy">{t(state, "Прокси", "Proxy")}</ToggleButton>
            </ToggleButtonGroup>
            <Typography variant="body2" color="text.secondary">{connection.modeLabel}</Typography>
          </Stack>
        </Stack>
      </Card>

      {(connection.connected || selectedApps > 0 || selectedSites > 0) && (
        <Stack className="home-metrics" direction="row" useFlexGap sx={{ gap: 1, flexWrap: "wrap", justifyContent: "center" }}>
          {connection.connected && (
            <Chip variant="outlined" icon={<ScheduleRoundedIcon color="primary" />}
              label={`${t(state, "Сессия", "Session")} ${connection.duration} · ${connection.download} · ${connection.upload}`} />
          )}
          {selectedApps > 0 && (
            <Chip variant="outlined" icon={<AppsRoundedIcon color="primary" />}
              label={`${settings.routingMode === 0 ? t(state, "Приложения", "Apps") : t(state, "Исключено приложений", "Excluded apps")}: ${selectedApps}`} />
          )}
          {selectedSites > 0 && (
            <Chip variant="outlined" icon={<PublicRoundedIcon color="primary" />}
              label={`${settings.domainsWhitelist ? t(state, "Сайты", "Sites") : t(state, "Исключено сайтов", "Excluded sites")}: ${selectedSites}`} />
          )}
        </Stack>
      )}
    </Box>
  );
}
