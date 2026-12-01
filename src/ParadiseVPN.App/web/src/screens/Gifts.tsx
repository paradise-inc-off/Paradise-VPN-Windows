import { Button, Card, Stack, Tab, Tabs, TextField, Typography } from "@mui/material";
import { useState } from "react";
import { call } from "../bridge";
import { t } from "../chrome";
import type { AppState } from "../types";
import { DetailHeader } from "./shared";

export function GiftsScreen({ state, onBack }: { state: AppState; onBack: () => void }) {
  const [code, setCode] = useState("");
  const tab = state.gifts.tab === "activate" ? 1 : state.gifts.tab === "my_gifts" ? 2 : 0;
  return (
    <Stack spacing={2}>
      <DetailHeader title={t(state, "Подарки", "Gifts")} subtitle={t(state, "Дарите свободу интернета", "Share internet freedom")} backLabel={t(state, "Назад в раздел «Ещё»", "Back to More")} onBack={onBack} />
      <Tabs
        value={tab}
        onChange={(_, value: number) => void call("giftTab", { tab: value === 1 ? "activate" : value === 2 ? "my_gifts" : "buy" })}
      >
        <Tab label={t(state, "Купить", "Buy")} />
        <Tab label={t(state, "Активировать", "Activate")} />
        <Tab label={t(state, "Мои подарки", "My gifts")} />
      </Tabs>
      {tab === 0 && (
        <Stack spacing={1.5}>
          <Card sx={{ p: 2 }}><Typography sx={{ fontWeight: 800 }}>{state.gifts.tariff}</Typography></Card>
          <Card sx={{ p: 2, bgcolor: "success.light", boxShadow: "inset 0 0 0 1px var(--mui-palette-success-main)" }}>
            <Typography color="success.main" sx={{ fontWeight: 800 }}>{state.gifts.promo}</Typography>
            <Typography variant="body2" color="text.secondary">{state.gifts.discount}</Typography>
          </Card>
          {state.gifts.periods.map((period) => (
            <Button
              key={period.days}
              onClick={() => void call("giftPeriod", { days: period.days })}
              variant={state.gifts.period === period.days ? "contained" : "outlined"}
              sx={{ justifyContent: "space-between", borderRadius: "2px" }}
            >
              <span>{period.label}</span>
              <span>{period.price}</span>
            </Button>
          ))}
          <Card sx={{ p: 2, bgcolor: "var(--paradise-surface-high)" }}>
            <Typography sx={{ fontWeight: 800 }}>{t(state, "Оплата с баланса", "Pay from balance")}</Typography>
            <Typography variant="body2" color="text.secondary">{state.gifts.balanceLabel}</Typography>
          </Card>
          <Button variant="contained" disabled={!state.gifts.enoughBalance} onClick={() => void call("buyGift")}>{state.gifts.button}</Button>
          {!state.gifts.enoughBalance && <Typography variant="body2" color="error" sx={{ textAlign: "center" }}>{t(state, "Недостаточно средств. Сначала пополните баланс.", "Not enough funds. Add funds first.")}</Typography>}
        </Stack>
      )}
      {tab === 1 && (
        <Card sx={{ p: 2.5 }}>
          <TextField label={t(state, "Подарочный код", "Gift code")} value={code} onChange={(event) => setCode(event.target.value)} />
          <Button sx={{ mt: 2 }} variant="contained" onClick={() => void call("activateGift", { code })}>{t(state, "Активировать", "Activate")}</Button>
        </Card>
      )}
      {tab === 2 && (
        <Stack spacing={1}>
          {state.gifts.mine.map((gift) => (
            <Card key={gift.code} sx={{ p: 2 }}>
              <Stack direction="row" sx={{ alignItems: "center" }}>
                <div style={{ flex: 1 }}>
                  <Typography sx={{ fontFamily: "var(--paradise-mono)", fontWeight: 800 }}>{gift.code}</Typography>
                  <Typography color="text.secondary">{gift.description}</Typography>
                </div>
                <Typography color="success.main" sx={{ fontWeight: 700, mr: 1 }}>{gift.status}</Typography>
                <Button onClick={() => void call("copy", { what: "text", text: gift.code })}>{t(state, "Копировать", "Copy")}</Button>
              </Stack>
            </Card>
          ))}
        </Stack>
      )}
    </Stack>
  );
}
