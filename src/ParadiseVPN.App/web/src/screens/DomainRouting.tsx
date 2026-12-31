import { AddRoundedIcon, DeleteOutlineRoundedIcon, LanguageRoundedIcon } from "../icons";
import { Box, Button, Card, IconButton, Stack, Switch, TextField, ToggleButton, ToggleButtonGroup, Typography } from "@mui/material";
import { useState } from "react";
import { call } from "../bridge";
import { t } from "../chrome";
import type { AppState } from "../types";
import { DetailHeader } from "./shared";

export function DomainRoutingScreen({ state, onBack }: { state: AppState; onBack: () => void }) {
  const [domain, setDomain] = useState("");
  const [error, setError] = useState("");
  const enabled = state.settings.domainsEnabled;
  const whitelist = state.settings.domainsWhitelist;

  const add = async () => {
    try {
      await call("domainAdd", { domain });
      setDomain("");
      setError("");
    } catch (reason) {
      setError(reason instanceof Error ? reason.message : t(state, "Не удалось добавить домен", "Could not add the domain"));
    }
  };

  return (
    <Stack spacing={2.5}>
      <DetailHeader
        title={t(state, "Сайты через VPN", "Sites using VPN")}
        subtitle={t(state, "Раздельная маршрутизация для доменов", "Split tunneling for domains")}
        backLabel={t(state, "Назад в раздел «Ещё»", "Back to More")}
        onBack={onBack}
      />
      <Card sx={{ p: 2.5 }}>
        <Stack direction="row" spacing={2} sx={{ alignItems: "center" }}>
          <Box sx={{ width: 54, height: 54, display: "grid", placeItems: "center", borderRadius: "2px", bgcolor: "var(--paradise-primary-container)", color: "primary.main" }}>
            <LanguageRoundedIcon />
          </Box>
          <Box sx={{ flex: 1 }}>
            <Typography variant="h6">{t(state, "Маршрутизация сайтов", "Site routing")}</Typography>
            <Typography variant="body2" color="text.secondary">{state.settings.domainsSummary}</Typography>
          </Box>
          <Switch checked={enabled} onChange={(_, checked) => void call("domainRouting", { enabled: checked })} slotProps={{ input: { "aria-label": t(state, "Маршрутизация сайтов", "Site routing") } }} />
        </Stack>
      </Card>

      <Card sx={{ p: 2.5, opacity: enabled ? 1 : 0.62 }}>
        <ToggleButtonGroup
          exclusive
          fullWidth
          disabled={!enabled}
          aria-label={t(state, "Режим маршрутизации", "Routing mode")}
          value={whitelist ? "allow" : "block"}
          onChange={(_, value: string | null) => {
            if (value) void call("domainMode", { whitelist: value === "allow" });
          }}
          sx={{ mb: 2 }}
        >
          <ToggleButton value="allow">{t(state, "Белый список", "Allow list")}</ToggleButton>
          <ToggleButton value="block">{t(state, "Чёрный список", "Block list")}</ToggleButton>
        </ToggleButtonGroup>
        <Typography variant="body2" color="text.secondary">
          {whitelist
            ? t(state, "Распознанные сайты из списка и их поддомены идут через VPN. Для остальных действуют правила приложений, затем прямое подключение.", "Recognized sites on the list and their subdomains use VPN. Other traffic follows app rules, then connects directly.")
            : t(state, "Распознанные сайты из списка и их поддомены обходят VPN. Остальные соединения следуют правилам приложений и профиля.", "Recognized sites on the list and their subdomains bypass VPN. Other connections follow app and profile rules.")}
          {" "}{t(state, "Пустой список не меняет маршруты. Правила DNS и блокировки профиля сохраняются.", "An empty list does not change routes. Profile DNS and blocking rules stay in effect.")}
        </Typography>
        <Stack direction={{ xs: "column", md: "row" }} spacing={1.5} sx={{ mt: 2, alignItems: "center" }}>
          <TextField
            fullWidth
            disabled={!enabled}
            value={domain}
            error={Boolean(error)}
            placeholder={t(state, "Домен (напр. google.com)", "Domain (e.g. google.com)")}
            slotProps={{ htmlInput: { "aria-label": t(state, "Домен", "Domain") } }}
            onChange={(event) => {
              setDomain(event.target.value);
              setError("");
            }}
            onKeyDown={(event) => {
              if (event.key === "Enter") {
                event.preventDefault();
                void add();
              }
            }}
            sx={{ flex: 1 }}
          />
          <Button variant="contained" startIcon={<AddRoundedIcon />} disabled={!enabled || !domain.trim()} onClick={() => void add()} sx={{ height: 56, px: 3, flexShrink: 0, width: { xs: "100%", md: "auto" } }}>
            {t(state, "Добавить", "Add")}
          </Button>
        </Stack>
        {error && <Typography variant="body2" color="error" sx={{ mt: 0.75 }}>{error}</Typography>}
        <Stack sx={{ mt: 2, borderRadius: "2px", border: "1px solid", borderColor: "divider", overflow: "hidden" }}>
          {state.settings.domains.map((item) => (
            <Stack key={item} direction="row" spacing={2} sx={{ alignItems: "center", px: 2, py: 1.25, borderBottom: "1px solid", borderColor: "divider", "&:last-child": { borderBottom: 0 } }}>
              <Typography sx={{ flex: 1, fontWeight: 650 }}>{item}</Typography>
              <IconButton aria-label={t(state, `Удалить ${item}`, `Remove ${item}`)} disabled={!enabled} onClick={() => void call("domainRemove", { domain: item })} sx={{ width: 40, height: 40, borderRadius: "2px", bgcolor: "transparent", "&:hover": { bgcolor: "action.hover" } }}>
                <DeleteOutlineRoundedIcon />
              </IconButton>
            </Stack>
          ))}
          {!state.settings.domains.length && (
            <Typography color="text.secondary" sx={{ px: 2.5, py: 2.5, textAlign: "center" }}>
              {t(state, "Домены ещё не добавлены", "No domains added yet")}
            </Typography>
          )}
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
