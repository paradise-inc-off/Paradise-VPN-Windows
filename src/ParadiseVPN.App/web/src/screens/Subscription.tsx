import { AddRoundedIcon, ChevronRightRoundedIcon, CloseRoundedIcon, ContentCopyRoundedIcon, DevicesRoundedIcon, LinkRoundedIcon, RemoveRoundedIcon, SpeedRoundedIcon, SyncRoundedIcon, WorkspacePremiumRoundedIcon } from "../icons";
import { Box, Button, Card, CircularProgress, Dialog, DialogActions, DialogContent, DialogTitle, IconButton, Stack, Switch, TextField, Typography } from "@mui/material";
import { useEffect, useState } from "react";
import { call } from "../bridge";
import { t } from "../chrome";
import type { AppState, Page } from "../types";

function deviceCountLabel(count: number, english: boolean) {
  if (english) return `${count} ${count === 1 ? "device" : "devices"}`;
  const mod10 = count % 10;
  const mod100 = count % 100;
  const noun = mod10 === 1 && mod100 !== 11 ? "устройство" : mod10 >= 2 && mod10 <= 4 && (mod100 < 12 || mod100 > 14) ? "устройства" : "устройств";
  return `${count} ${noun}`;
}

export function SubscriptionScreen({ state, open }: { state: AppState; open: (page: Page) => void }) {
  const [rename, setRename] = useState<{ hwid: string; name: string } | null>(null);
  const [deviceShopOpen, setDeviceShopOpen] = useState(false);
  const [reduceOpen, setReduceOpen] = useState(false);
  const [reissueOpen, setReissueOpen] = useState(false);
  const [renewOpen, setRenewOpen] = useState(false);
  const [renewDays, setRenewDays] = useState<number | null>(null);
  const [purchaseOpen, setPurchaseOpen] = useState(false);
  const [purchaseChoice, setPurchaseChoice] = useState<{ tariffId: number; days: number; priceKopeks: number } | null>(null);
  useEffect(() => { void call("prepareDevices"); }, []);

  const openDeviceShop = () => {
    setDeviceShopOpen(true);
    void call("prepareDevices");
  };

  const buyDevices = async () => {
    await call("buyDevices");
    setDeviceShopOpen(false);
  };

  const selectedRenewal = state.renewals.find((option) => option.days === renewDays) ?? state.renewals[0];
  const priceLoading = state.deviceShop.loading;
  const canBuy = state.deviceShop.available && state.deviceShop.enoughBalance && !priceLoading && !state.busy && Boolean(state.deviceShop.cost);

  return (
    <Stack spacing={1.5}>
      <Typography variant="h3">{t(state, "Подписка", "Plan")}</Typography>
      <Card sx={{ p: 2.5, borderColor: state.account.active ? "primary.main" : "divider", bgcolor: "background.paper" }}>
        <Stack direction="row" spacing={1.5} sx={{ alignItems: "center" }}>
          <Box sx={{ width: 46, height: 46, display: "grid", placeItems: "center", borderRadius: "2px", bgcolor: "background.paper", color: "primary.main" }}><WorkspacePremiumRoundedIcon /></Box>
          <Box sx={{ flex: 1 }}>
            <Typography variant="overline" color="primary" sx={{ fontWeight: 800 }}>{state.account.tariff || "PARADISE"}</Typography>
            <Typography variant="h5" sx={{ fontWeight: 800 }}>{state.account.active ? t(state, "Текущий тариф", "Current plan") : t(state, "Нет активного тарифа", "No active plan")}</Typography>
          </Box>
          {state.account.active && (
            <Typography sx={{ px: 1.5, py: 0.75, borderRadius: "2px", bgcolor: "background.paper", fontWeight: 800, fontSize: 13 }}>{state.account.activeLabel}</Typography>
          )}
        </Stack>
        {state.account.active ? (
          <Box sx={{ mt: 2.5 }}>
            <Typography>{t(state, "Осталось", "Remaining")}</Typography>
            <Typography variant="h4" color="primary" sx={{ fontWeight: 800 }}>{state.account.time}</Typography>
            <Typography sx={{ mt: 0.75 }} color="text.secondary">{state.account.traffic}</Typography>
          </Box>
        ) : (
          <Typography sx={{ mt: 2 }} color="text.secondary">{t(state, "Выберите тариф и оплатите подписку с баланса.", "Choose a plan and pay from your balance.")}</Typography>
        )}
        <Button fullWidth variant="contained" sx={{ mt: 2.25, minHeight: 52 }} disabled={state.busy} onClick={() => { if (state.account.hasSubscription && state.renewals.length) { setRenewDays(state.renewals[0]?.days ?? null); setRenewOpen(true); } else { setPurchaseChoice(null); setPurchaseOpen(true); void call("purchaseOptions"); } }}>
          {state.account.hasSubscription ? t(state, "Продлить подписку", "Renew subscription") : t(state, "Купить подписку", "Buy subscription")}
        </Button>
      </Card>

      <Card sx={{ p: 2, display: "flex", alignItems: "center", gap: 1.5 }}>
        <Box sx={{ width: 46, height: 46, display: "grid", placeItems: "center", borderRadius: "2px", bgcolor: "var(--paradise-surface-highest)", color: "primary.main" }}><DevicesRoundedIcon /></Box>
        <Box sx={{ flex: 1 }}>
          <Typography sx={{ fontWeight: 800 }}>{t(state, "Мои устройства", "My devices")}</Typography>
          <Typography variant="body2" color="text.secondary">{state.account.devices || t(state, "Нет данных", "No data")}</Typography>
        </Box>
        <IconButton aria-label={t(state, "Докупить устройства", "Add device slots")} disabled={!state.deviceShop.available} onClick={openDeviceShop}><AddRoundedIcon /></IconButton>
      </Card>

      {state.account.hasSubscription && state.deviceShop.current > state.deviceShop.min && (
        <Card className="pressable" onClick={() => setReduceOpen(true)} role="button" tabIndex={0} onKeyDown={(event) => { if (event.key === "Enter" || event.key === " ") setReduceOpen(true); }} sx={{ p: 2, display: "flex", alignItems: "center", gap: 1.5, cursor: "pointer" }}>
          <Box sx={{ width: 46, height: 46, display: "grid", placeItems: "center", borderRadius: "2px", bgcolor: "var(--paradise-surface-highest)", color: "primary.main" }}><RemoveRoundedIcon /></Box>
          <Box sx={{ flex: 1 }}>
            <Typography sx={{ fontWeight: 800 }}>{t(state, "Уменьшить лимит", "Reduce device limit")}</Typography>
            <Typography variant="body2" color="text.secondary">{t(state, `Сейчас ${deviceCountLabel(state.deviceShop.current, false)}`, `${deviceCountLabel(state.deviceShop.current, true)} now`)}</Typography>
          </Box>
          <ChevronRightRoundedIcon color="action" />
        </Card>
      )}

      {state.account.subscriptionLink && (
        <Card sx={{ p: 2, display: "flex", alignItems: "center", gap: 1.5 }}>
          <Box sx={{ width: 46, height: 46, display: "grid", placeItems: "center", borderRadius: "2px", bgcolor: "var(--paradise-surface-highest)", color: "primary.main" }}><LinkRoundedIcon /></Box>
          <Box sx={{ flex: 1 }}>
            <Typography sx={{ fontWeight: 800 }}>{t(state, "Ссылка подписки", "Subscription link")}</Typography>
            <Typography variant="body2" color="text.secondary">{t(state, "Нажмите, чтобы скопировать", "Click to copy")}</Typography>
          </Box>
          <IconButton aria-label={t(state, "Скопировать ссылку подписки", "Copy subscription link")} onClick={() => void call("copy", { what: "subscription" })}><ContentCopyRoundedIcon /></IconButton>
        </Card>
      )}

      <Card sx={{ p: 2, display: "flex", alignItems: "center", gap: 1.5 }}>
        <Box sx={{ width: 46, height: 46, display: "grid", placeItems: "center", borderRadius: "2px", bgcolor: "var(--paradise-surface-highest)", color: "primary.main" }}><SpeedRoundedIcon /></Box>
        <Box>
          <Typography sx={{ fontWeight: 800 }}>{t(state, "Локации", "Locations")}</Typography>
          <Typography variant="body2" color="text.secondary">{state.account.locations || t(state, "Нет данных", "No data")}</Typography>
        </Box>
      </Card>

      <Card sx={{ p: 2, display: "flex", alignItems: "center", justifyContent: "space-between" }}>
        <Stack direction="row" spacing={1.5} sx={{ alignItems: "center" }}>
          <Box sx={{ width: 46, height: 46, display: "grid", placeItems: "center", borderRadius: "2px", bgcolor: "var(--paradise-surface-highest)", color: "primary.main" }}><SyncRoundedIcon /></Box>
          <div>
            <Typography sx={{ fontWeight: 800 }}>{t(state, "Автопродление", "Auto-renew")}</Typography>
            <Typography variant="body2" color="text.secondary">{state.account.autopayHint}</Typography>
          </div>
        </Stack>
        <Switch checked={state.account.autopay} onChange={(_, checked) => void call("autopay", { enabled: checked })} slotProps={{ input: { "aria-label": t(state, "Автопродление", "Auto-renew") } }} />
      </Card>

      {state.account.trial && (
        <Card sx={{ p: 2, display: "flex", alignItems: "center", gap: 2 }}>
          <div style={{ flex: 1 }}>
            <Typography sx={{ fontWeight: 800 }}>{t(state, "Пробный период", "Trial")}</Typography>
            <Typography color="text.secondary">{state.account.trialSummary}</Typography>
          </div>
          <Button variant="contained" onClick={() => void call("trial")}>{t(state, "Активировать", "Activate")}</Button>
        </Card>
      )}

      <Card sx={{ p: 2.5 }}>
        <Typography sx={{ fontWeight: 800 }}>{t(state, "Подключённые устройства", "Connected devices")}</Typography>
        <Typography variant="body2" color="text.secondary" sx={{ mb: 1.5 }}>{t(state, "Можно переименовать или отключить устройство прямо здесь", "You can rename or disconnect a device here")}</Typography>
        <Stack spacing={1}>
          {state.devices.map((device) => (
            <Stack key={device.hwid} direction="row" spacing={1} sx={{ alignItems: "center", minHeight: 52 }}>
              <div style={{ flex: 1 }}>
                <Typography sx={{ fontWeight: 700 }}>{device.name}</Typography>
                <Typography variant="body2" color="text.secondary">{device.os}{device.hwid === state.settings.hwid ? ` · ${device.hwid}` : ""}</Typography>
              </div>
              <Button onClick={() => setRename({ hwid: device.hwid, name: device.name })}>{t(state, "Имя", "Rename")}</Button>
              <Button color="error" onClick={() => void call("deleteDevice", { hwid: device.hwid })}>{t(state, "Отключить", "Remove")}</Button>
            </Stack>
          ))}
        </Stack>
        <Dialog open={rename !== null} onClose={() => setRename(null)} fullWidth maxWidth="xs" aria-labelledby="rename-device-title">
          <DialogTitle id="rename-device-title">{t(state, "Имя устройства", "Device name")}</DialogTitle>
          <DialogContent>
            <TextField
              autoFocus
              fullWidth
              label={t(state, "Название", "Name")}
              value={rename?.name ?? ""}
              onChange={(event) => setRename((current) => current ? { ...current, name: event.target.value.slice(0, 48) } : current)}
              onKeyDown={(event) => {
                if (event.key === "Enter" && rename?.name.trim()) {
                  event.preventDefault();
                  void call("renameDevice", rename);
                  setRename(null);
                }
              }}
              sx={{ mt: 1 }}
            />
          </DialogContent>
          <DialogActions sx={{ px: 3, pb: 2.5 }}>
            <Button onClick={() => setRename(null)}>{t(state, "Отмена", "Cancel")}</Button>
            <Button
              variant="contained"
              disabled={!rename?.name.trim()}
              onClick={() => {
                if (!rename?.name.trim()) return;
                void call("renameDevice", rename);
                setRename(null);
              }}
            >
              {t(state, "Сохранить", "Save")}
            </Button>
          </DialogActions>
        </Dialog>
      </Card>

      {state.account.hasSubscription && (
        <Card className="pressable" onClick={() => setReissueOpen(true)} role="button" tabIndex={0} onKeyDown={(event) => { if (event.key === "Enter" || event.key === " ") setReissueOpen(true); }} sx={{ p: 2, display: "flex", alignItems: "center", gap: 1.5, cursor: "pointer" }}>
          <Box sx={{ flex: 1 }}>
            <Typography color="primary" sx={{ fontWeight: 800 }}>{t(state, "Перевыпустить подписку", "Reissue subscription")}</Typography>
            <Typography variant="body2" color="text.secondary">{t(state, "Новая ссылка, сброс устройств", "New link, reset connected devices")}</Typography>
          </Box>
          <Box sx={{ width: 46, height: 46, display: "grid", placeItems: "center", borderRadius: "2px", bgcolor: "var(--paradise-surface-highest)", color: "primary.main" }}><SyncRoundedIcon /></Box>
        </Card>
      )}

      <Dialog open={reduceOpen} onClose={() => setReduceOpen(false)} fullWidth maxWidth="xs" aria-labelledby="reduce-limit-title">
        <DialogTitle id="reduce-limit-title">{t(state, "Уменьшить лимит", "Reduce device limit")}</DialogTitle>
        <DialogContent>
          <Typography color="text.secondary">
            {t(state, "Нельзя поставить лимит меньше, чем сейчас подключено устройств.", "The limit cannot be lower than the number of connected devices.")}
          </Typography>
          <Stack direction="row" sx={{ alignItems: "center", justifyContent: "space-between", mt: 2 }}>
            <IconButton aria-label={t(state, "Уменьшить", "Decrease")} disabled={state.deviceShop.reduce <= state.deviceShop.min} onClick={() => void call("reduceDeviceCount", { delta: -1 })}><RemoveRoundedIcon /></IconButton>
            <Typography variant="h5" sx={{ fontWeight: 800 }}>{state.deviceShop.reduce}</Typography>
            <IconButton aria-label={t(state, "Увеличить", "Increase")} disabled={state.deviceShop.reduce >= state.deviceShop.current - 1} onClick={() => void call("reduceDeviceCount", { delta: 1 })}><AddRoundedIcon /></IconButton>
          </Stack>
        </DialogContent>
        <DialogActions sx={{ px: 3, pb: 2.5 }}>
          <Button onClick={() => setReduceOpen(false)}>{t(state, "Отмена", "Cancel")}</Button>
          <Button variant="contained" disabled={state.busy || state.deviceShop.reduce < state.deviceShop.min || state.deviceShop.reduce >= state.deviceShop.current} onClick={() => { void call("reduceDevices"); setReduceOpen(false); }}>{t(state, "Сохранить", "Save")}</Button>
        </DialogActions>
      </Dialog>

      <Dialog open={reissueOpen} onClose={() => !state.busy && setReissueOpen(false)} fullWidth maxWidth="xs" aria-labelledby="reissue-title">
        <DialogTitle id="reissue-title">{t(state, "Перевыпустить подписку?", "Reissue subscription?")}</DialogTitle>
        <DialogContent>
          <Typography color="text.secondary">
            {t(state, "Будет сгенерирована новая ссылка на подписку, а все текущие подключённые устройства будут отключены. Вам потребуется заново подключить ваши устройства.", "A new subscription link will be generated, and all currently connected devices will be disconnected. You will need to reconnect your devices.")}
          </Typography>
        </DialogContent>
        <DialogActions sx={{ px: 3, pb: 2.5 }}>
          <Button onClick={() => setReissueOpen(false)} disabled={state.busy}>{t(state, "Отмена", "Cancel")}</Button>
          <Button color="error" variant="contained" disabled={state.busy} onClick={() => { void call("revoke"); setReissueOpen(false); }}>{t(state, "Перевыпустить", "Reissue")}</Button>
        </DialogActions>
      </Dialog>

      <Dialog open={purchaseOpen} onClose={() => setPurchaseOpen(false)} fullWidth maxWidth="sm" aria-labelledby="purchase-title">
        <DialogTitle id="purchase-title">{t(state, "Купить подписку", "Buy subscription")}</DialogTitle>
        <DialogContent>
          <Typography sx={{ mb: 2 }}>{t(state, "Ваш баланс", "Your balance")}: {state.account.balance}</Typography>
          {state.busy && <CircularProgress size={24} />}
          {!state.busy && !state.purchaseTariffs.length && <Typography>{t(state, "Нет доступных тарифов. Попробуйте обновить данные.", "No plans available. Try refreshing.")}</Typography>}
          <Stack spacing={2}>
            {state.purchaseTariffs.map(tariff => <Card key={tariff.id} sx={{ p: 2 }}>
              <Typography variant="h6">{tariff.name}</Typography>
              <Typography variant="body2" color="text.secondary">{tariff.description}</Typography>
              <Typography variant="body2">{deviceCountLabel(tariff.devices, state.english)}</Typography>
              <Stack direction="row" spacing={1} useFlexGap sx={{ mt: 1.5, flexWrap: "wrap" }}>
                {tariff.periods.map(period => <Button key={period.days} variant={purchaseChoice?.tariffId === tariff.id && purchaseChoice.days === period.days ? "contained" : "outlined"} onClick={() => setPurchaseChoice({ tariffId: tariff.id, days: period.days, priceKopeks: period.priceKopeks })}>{period.days} {t(state, "дней", "days")} · {period.price}</Button>)}
              </Stack>
            </Card>)}
          </Stack>
        </DialogContent>
        <DialogActions sx={{ px: 3, pb: 2 }}>
          <Button onClick={() => setPurchaseOpen(false)}>{t(state, "Отмена", "Cancel")}</Button>
          {purchaseChoice && purchaseChoice.priceKopeks > state.account.balanceKopeks
            ? <Button variant="contained" onClick={() => { setPurchaseOpen(false); open("balance"); }}>{t(state, "Пополнить баланс", "Add funds")}</Button>
            : <Button variant="contained" disabled={!purchaseChoice || state.busy} onClick={async () => { if (purchaseChoice) { await call("purchaseTariff", purchaseChoice); setPurchaseOpen(false); } }}>{t(state, "Купить с баланса", "Buy from balance")}</Button>}
        </DialogActions>
      </Dialog>

      <Dialog open={renewOpen} onClose={() => setRenewOpen(false)} fullWidth maxWidth="md" aria-labelledby="renew-title">
        <DialogContent sx={{ p: 2.5 }}>
          <Stack spacing={2}>
            <Stack direction="row" sx={{ alignItems: "center" }}>
              <Typography id="renew-title" variant="h5" sx={{ flex: 1, fontWeight: 800 }}>{t(state, "Продлить подписку", "Renew subscription")}</Typography>
              <IconButton aria-label={t(state, "Закрыть", "Close")} onClick={() => setRenewOpen(false)}><CloseRoundedIcon /></IconButton>
            </Stack>
            <Stack direction="row" sx={{ alignItems: "center" }}>
              <Typography sx={{ fontWeight: 800 }}>{state.account.tariff}</Typography>
            </Stack>
            <Card sx={{ px: 2, py: 1.25, bgcolor: "var(--paradise-surface-high)" }}>
              <Typography variant="body2" color="text.secondary">
                {t(state, "Трафик", "Traffic")}: {state.account.traffic}{"  ·  "}
                {t(state, "Устройства", "Devices")}: {state.deviceShop.current}
                {selectedRenewal && selectedRenewal.extraDevices > 0 && <Box component="span" sx={{ color: "primary.main" }}> (+{selectedRenewal.extraDevices})</Box>}
              </Typography>
            </Card>
            <Typography variant="body2" color="text.secondary">{t(state, "Выберите период", "Choose a period")}</Typography>
            <Box sx={{ display: "grid", gridTemplateColumns: { xs: "1fr", sm: "1fr 1fr 1fr" }, gap: 1.25 }}>
              {state.renewals.map((option) => {
                const selected = selectedRenewal?.days === option.days;
                return (
                  <Card key={option.days} onClick={() => setRenewDays(option.days)} role="button" tabIndex={0} aria-pressed={selected} sx={{ p: 1.75, cursor: "pointer", borderColor: selected ? "primary.main" : "divider", bgcolor: selected ? "rgba(255, 94, 31, 0.14)" : "background.paper" }}>
                    <Typography sx={{ fontWeight: 800 }}>{option.label}</Typography>
                    <Typography color="primary" sx={{ fontWeight: 800, mt: 0.5 }}>{option.price}</Typography>
                    {option.perMonth && <Typography variant="caption" color="text.secondary">{option.perMonth}</Typography>}
                  </Card>
                );
              })}
            </Box>
            {selectedRenewal && (
              <Card sx={{ p: 2, bgcolor: "var(--paradise-surface-high)" }}>
                <Stack spacing={1}>
                  <Stack direction="row" sx={{ justifyContent: "space-between" }}>
                    <Typography color="text.secondary">{t(state, `Тариф: ${selectedRenewal.label}`, `Plan: ${selectedRenewal.label}`)}</Typography>
                    <Typography>{selectedRenewal.tariffPrice}</Typography>
                  </Stack>
                  {selectedRenewal.extraDevices > 0 && (
                    <Stack direction="row" sx={{ justifyContent: "space-between" }}>
                      <Typography color="text.secondary">{t(state, `Доп. устройства (${selectedRenewal.extraDevices})`, `Extra devices (${selectedRenewal.extraDevices})`)}</Typography>
                      <Typography>{selectedRenewal.devicePrice}</Typography>
                    </Stack>
                  )}
                  <Stack direction="row" sx={{ justifyContent: "space-between", alignItems: "baseline", pt: 0.5 }}>
                    <Typography sx={{ fontWeight: 800 }}>{t(state, "К оплате", "To pay")}</Typography>
                    <Typography variant="h5" color="primary" sx={{ fontWeight: 800 }}>{selectedRenewal.price}</Typography>
                  </Stack>
                </Stack>
              </Card>
            )}
            <Button fullWidth variant="contained" sx={{ minHeight: 52 }} disabled={!selectedRenewal || state.busy} onClick={() => { if (selectedRenewal) void call("renew", { days: selectedRenewal.days }); setRenewOpen(false); }}>
              {t(state, "Купить", "Buy")}
            </Button>
          </Stack>
        </DialogContent>
      </Dialog>

      <Dialog open={deviceShopOpen} onClose={() => setDeviceShopOpen(false)} fullWidth maxWidth="sm" aria-labelledby="device-shop-title">
        <DialogContent sx={{ p: 2.5 }}>
          <Stack spacing={2}>
            <Stack direction="row" spacing={1.5} sx={{ alignItems: "center" }}>
              <Box sx={{ width: 46, height: 46, display: "grid", placeItems: "center", borderRadius: "2px", bgcolor: "var(--paradise-surface-highest)", color: "primary.main" }}><DevicesRoundedIcon /></Box>
              <Box sx={{ flex: 1 }}>
                <Typography id="device-shop-title" variant="h5" sx={{ fontWeight: 800 }}>{t(state, "Докупить устройства", "Add device slots")}</Typography>
                <Typography variant="body2" color="text.secondary">{t(state, "Увеличьте количество доступных устройств в подписке", "Increase the number of device slots in your subscription")}</Typography>
              </Box>
              <IconButton aria-label={t(state, "Закрыть", "Close")} onClick={() => setDeviceShopOpen(false)}><CloseRoundedIcon /></IconButton>
            </Stack>

            <Card sx={{ p: 2, bgcolor: "primary.light", borderColor: "primary.main" }}>
              <Stack direction="row" spacing={1.5} sx={{ alignItems: "center" }}>
                <WorkspacePremiumRoundedIcon color="primary" />
                <Box><Typography variant="body2">{t(state, "Ваш баланс", "Your balance")}</Typography><Typography variant="h5" sx={{ fontWeight: 800 }}>{state.account.balance}</Typography></Box>
              </Stack>
            </Card>

            <Box>
              <Typography sx={{ fontWeight: 700, mb: 1 }}>{t(state, "Количество слотов", "Number of slots")}</Typography>
              <Stack direction="row" sx={{ alignItems: "center", justifyContent: "space-between" }}>
                <IconButton aria-label={t(state, "Уменьшить", "Decrease")} disabled={state.deviceShop.add <= 1 || priceLoading} onClick={() => void call("deviceCount", { delta: -1 })}><RemoveRoundedIcon /></IconButton>
                <Typography variant="h5" sx={{ fontWeight: 800 }}>{deviceCountLabel(state.deviceShop.add, state.english)}</Typography>
                <IconButton aria-label={t(state, "Увеличить", "Increase")} disabled={state.deviceShop.add >= state.deviceShop.maxAdd || priceLoading} onClick={() => void call("deviceCount", { delta: 1 })}><AddRoundedIcon /></IconButton>
              </Stack>
              <Stack direction="row" spacing={1} sx={{ mt: 1 }}>
                {[1, 2, 3, 5].filter((count) => count <= state.deviceShop.maxAdd).map((count) => (
                  <Button key={count} fullWidth variant={state.deviceShop.add === count ? "contained" : "outlined"} disabled={priceLoading} onClick={() => void call("setDeviceCount", { count })}>+{count}</Button>
                ))}
              </Stack>
            </Box>

            <Card sx={{ p: 2, bgcolor: "var(--paradise-surface-high)" }}>
              <Stack direction="row" sx={{ justifyContent: "space-between", alignItems: "center" }}>
                <Typography color="text.secondary">{t(state, "Стоимость", "Cost")}</Typography>
                {priceLoading ? <CircularProgress size={18} /> : <Typography variant="h5" sx={{ fontWeight: 800 }}>{state.deviceShop.cost}</Typography>}
              </Stack>
              {!priceLoading && state.deviceShop.subtitle && <Typography variant="body2" color="text.secondary">{state.deviceShop.subtitle}</Typography>}
            </Card>

            <Button fullWidth variant="contained" disabled={!canBuy} onClick={() => void buyDevices()}>
              {priceLoading ? t(state, "Считаем стоимость…", "Calculating…") : t(state, `Купить за ${state.deviceShop.cost}`, `Buy for ${state.deviceShop.cost}`)}
            </Button>
            {!priceLoading && !state.deviceShop.enoughBalance && (
              <Button fullWidth variant="outlined" onClick={() => { setDeviceShopOpen(false); open("balance"); }}>{t(state, "Пополнить баланс", "Add funds")}</Button>
            )}
          </Stack>
        </DialogContent>
      </Dialog>
    </Stack>
  );
}
