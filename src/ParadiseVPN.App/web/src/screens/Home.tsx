import { ChevronRightRoundedIcon, PowerSettingsNewRoundedIcon, PrivacyTipRoundedIcon, ScheduleRoundedIcon, VerifiedUserRoundedIcon, WorkspacePremiumRoundedIcon } from "../icons";
import { Box, Button, ButtonBase, Card, Stack, ToggleButton, ToggleButtonGroup, Typography } from "@mui/material";
import { call } from "../bridge";
import { t } from "../chrome";
import { LocationMark } from "../flag";
import type { AppState, Page } from "../types";

export function HomeScreen({ state, open }: { state: AppState; open: (page: Page) => void }) {
  const { account, connection, location } = state;
  const statusColor = connection.connected ? "success.main"
    : connection.state === "Error" ? "error.main"
    : connection.transitioning ? "warning.main" : "text.secondary";
  const StatusIcon = connection.connected ? VerifiedUserRoundedIcon
    : connection.transitioning ? ScheduleRoundedIcon : PrivacyTipRoundedIcon;
  const status = connection.badge;
  const detail = connection.blockedReason
    || ((connection.transitioning || connection.state === "Error") ? connection.subtitle : "");

  return (
    <Box className="home-layout">
      <Card component="section" sx={{ p: 2.5 }}>
        <Stack spacing={2}>
          <Stack direction="row" spacing={1.5} sx={{ alignItems: "flex-start" }}>
            <WorkspacePremiumRoundedIcon color="primary" />
            <Box sx={{ flex: 1, minWidth: 0 }}>
              <Typography component="h2" variant="h5">{account.tariff}</Typography>
              <Typography variant="body2" color="text.secondary">{account.time}</Typography>
            </Box>
            {account.active && <Typography variant="caption" color="success.main">{account.activeLabel}</Typography>}
          </Stack>
          <Typography variant="body2" color="text.secondary">{account.devices}</Typography>
          <Button variant="outlined" fullWidth onClick={() => open("subscription")}>
            {t(state, "Открыть подписку", "Open subscription")}
          </Button>
        </Stack>
      </Card>

      <Card component="section" sx={{ p: 3 }}>
        <Stack spacing={2}>
          <Box role="status" aria-live="polite">
            <Box key={connection.state} className="connection-status">
              <Box sx={{ color: statusColor }}><StatusIcon /></Box>
              <Typography component="h1" variant="h2">{status}</Typography>
              {detail && <Typography color={statusColor} variant="body2" sx={{ mt: 1 }}>{detail}</Typography>}
            </Box>
          </Box>

          {connection.canConnect && (
            <ButtonBase onClick={() => open("locations")} className="location-link">
              <LocationMark location={location} />
              <Box sx={{ flex: 1, minWidth: 0 }}>
                <Typography variant="body2" color="text.secondary">{t(state, "Локация", "Location")}</Typography>
                <Typography sx={{ fontWeight: 700 }}>{location.name}</Typography>
                {location.subtitle && <Typography variant="body2" color="text.secondary">{location.subtitle}</Typography>}
              </Box>
              <ChevronRightRoundedIcon color="action" />
            </ButtonBase>
          )}

          <Button
            variant="contained"
            fullWidth
            startIcon={<PowerSettingsNewRoundedIcon />}
            disabled={connection.state === "Disconnecting" || state.busy || (!connection.connected && !connection.canConnect)}
            onClick={() => void call("toggle")}
          >
            {connection.action}
          </Button>

          <Stack direction="row" spacing={1.5} useFlexGap sx={{ alignItems: "center", flexWrap: "wrap", pt: 1 }}>
            <ToggleButtonGroup
              exclusive
              aria-label={t(state, "Режим подключения", "Connection mode")}
              value={connection.tun ? "tun" : "proxy"}
              onChange={(_, value: string | null) => { if (value) void call("mode", { mode: value }); }}
            >
              <ToggleButton value="tun">TUN</ToggleButton>
              <ToggleButton value="proxy">{t(state, "Прокси", "Proxy")}</ToggleButton>
            </ToggleButtonGroup>
            <Typography variant="body2" color="text.secondary">{connection.modeLabel}</Typography>
          </Stack>
          {connection.connected && (
            <Typography variant="body2" color="text.secondary" className="technical-value">
              {connection.duration} · {connection.download} · {connection.upload}
            </Typography>
          )}
        </Stack>
      </Card>
    </Box>
  );
}
