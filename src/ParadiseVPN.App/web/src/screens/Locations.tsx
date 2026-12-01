import { CheckRoundedIcon, CloudOffRoundedIcon, NetworkCheckRoundedIcon, PublicRoundedIcon, PushPinRoundedIcon, RefreshRoundedIcon, StarRoundedIcon } from "../icons";
import { Box, Card, CircularProgress, IconButton, Stack, Typography } from "@mui/material";
import { useEffect, useRef, useState } from "react";
import { call } from "../bridge";
import { t } from "../chrome";
import { LocationMark } from "../flag";
import type { AppState } from "../types";

type RefreshPhase = "idle" | "refreshing" | "done";

export function LocationsScreen({ state }: { state: AppState }) {
  const [refreshPhase, setRefreshPhase] = useState<RefreshPhase>("idle");
  const [pinging, setPinging] = useState(false);
  const refreshTimer = useRef<number | null>(null);

  useEffect(() => () => {
    if (refreshTimer.current !== null) window.clearTimeout(refreshTimer.current);
  }, []);

  const refresh = async () => {
    if (refreshTimer.current !== null) window.clearTimeout(refreshTimer.current);
    setRefreshPhase("refreshing");
    try {
      await call("refresh");
      setRefreshPhase("done");
      refreshTimer.current = window.setTimeout(() => setRefreshPhase("idle"), 2600);
    } catch {
      setRefreshPhase("idle");
    }
  };

  const ping = async () => {
    setPinging(true);
    try {
      await call("ping");
    } finally {
      setPinging(false);
    }
  };

  return (
    <Stack spacing={2}>
      <Stack direction="row" sx={{ alignItems: "center" }}>
        <Box sx={{ flex: 1 }}>
          <Typography variant="h3">{t(state, "Локации", "Locations")}</Typography>
          {refreshPhase !== "idle" && (
            <Stack direction="row" spacing={1} sx={{ alignItems: "center", mt: 0.5 }}>
              {refreshPhase === "refreshing"
                ? <CircularProgress size={14} thickness={5} />
                : <CheckRoundedIcon sx={{ fontSize: 16, color: "primary.main" }} />}
              <Typography variant="body2" color="text.secondary">
                {refreshPhase === "refreshing"
                  ? t(state, "Обновляем локации…", "Refreshing locations…")
                  : t(state, "Локации обновлены", "Locations updated")}
              </Typography>
            </Stack>
          )}
        </Box>
        <Stack direction="row" spacing={1} sx={{ ml: 2 }}>
          <IconButton aria-label={t(state, "Проверить пинг", "Check ping")} disabled={pinging} onClick={() => void ping()} sx={{ bgcolor: "var(--paradise-surface-high)" }}>
            {pinging ? <CircularProgress size={20} thickness={5} /> : <NetworkCheckRoundedIcon />}
          </IconButton>
          <IconButton aria-label={t(state, "Обновить", "Refresh")} disabled={refreshPhase === "refreshing"} onClick={() => void refresh()} sx={{ bgcolor: "var(--paradise-surface-high)" }}>
            {refreshPhase === "refreshing" ? <CircularProgress size={20} thickness={5} color="primary" /> : <RefreshRoundedIcon />}
          </IconButton>
        </Stack>
      </Stack>
      <Stack spacing={1}>
        {!state.connection.canConnect && <Card sx={{ p: 3 }}><Typography>{state.connection.blockedReason}</Typography></Card>}
        {state.locations.map((location) => {
          const pingText = location.reachable && /\d/.test(location.quality) ? location.quality : "";
          const unavailable = !location.automatic && location.checked && !location.reachable;
          return (
            <Card
              key={location.id}
              className="pressable"
              onClick={(event) => {
                if ((event.target as HTMLElement).closest("button")) return;
                void call("selectLocation", { locationId: location.id });
              }}
              onKeyDown={(event) => {
                if (event.key === "Enter" || event.key === " ") {
                  event.preventDefault();
                  void call("selectLocation", { locationId: location.id });
                }
              }}
              role="button"
              tabIndex={0}
              aria-pressed={location.selected}
              sx={{
                p: 1.75,
                cursor: "pointer",
                bgcolor: location.selected ? "primary.light" : "background.paper",
                color: "text.primary",
                borderColor: location.selected ? "primary.main" : "divider",
                boxShadow: "none",
              }}
            >
              <Stack direction="row" spacing={1.75} sx={{ alignItems: "center" }}>
                <LocationMark location={location} />
                <Box sx={{ flex: 1, minWidth: 0 }}>
                  <Typography sx={{ fontWeight: 800 }}>{location.name}</Typography>
                  {location.subtitle && (
                    <Typography variant="body2" sx={{ mt: 0.25, color: "text.secondary" }}>
                      {location.subtitle}
                    </Typography>
                  )}
                  {pingText && (
                    <Typography sx={{ mt: 0.25, fontSize: 12, fontFamily: "var(--paradise-mono)", color: (location.latency ?? 0) <= 800 ? "success.main" : "warning.main" }}>
                      {pingText}
                    </Typography>
                  )}
                  {unavailable && (
                    <Box sx={{ mt: 0.25, lineHeight: 0 }}>
                      <CloudOffRoundedIcon color="error" sx={{ fontSize: 16 }} />
                    </Box>
                  )}
                </Box>
                {location.canPin && (
                  <IconButton
                    aria-label={location.pinned ? t(state, "Открепить", "Unpin") : t(state, "Закрепить", "Pin")}
                    aria-pressed={location.pinned}
                    onPointerDown={(event) => {
                      event.stopPropagation();
                      event.currentTarget.setPointerCapture(event.pointerId);
                    }}
                    onClick={(event) => {
                      event.stopPropagation();
                      event.preventDefault();
                      void call("pinLocation", { locationId: location.id });
                    }}
                  >
                    <PushPinRoundedIcon color={location.pinned ? "primary" : "var(--mui-palette-text-secondary)"} weight={location.pinned ? "fill" : "regular"} />
                  </IconButton>
                )}
                <Box sx={{ width: 36, height: 36, display: "grid", placeItems: "center", borderRadius: "2px", bgcolor: location.selected ? "primary.main" : "var(--paradise-surface-highest)", color: location.selected ? "primary.contrastText" : "text.secondary", transition: "background-color 220ms cubic-bezier(0.2, 0, 0, 1), color 220ms cubic-bezier(0.2, 0, 0, 1)" }}>
                  {location.selected ? <CheckRoundedIcon fontSize="small" /> : location.automatic ? <StarRoundedIcon fontSize="small" /> : <PublicRoundedIcon fontSize="small" />}
                </Box>
              </Stack>
            </Card>
          );
        })}
      </Stack>
    </Stack>
  );
}
