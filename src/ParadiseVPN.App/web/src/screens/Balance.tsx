import { CheckRoundedIcon, PaymentRoundedIcon, StarsRoundedIcon } from "../icons";
import { Box, Button, ButtonBase, Card, Stack, TextField, Typography } from "@mui/material";
import { useEffect, useState } from "react";
import { call } from "../bridge";
import { t } from "../chrome";
import type { AppState } from "../types";

const amounts = [149, 299, 599, 999];

export function BalanceScreen({ state }: { state: AppState }) {
  const [amount, setAmount] = useState("149");
  const [promo, setPromo] = useState("");
  const [payment, setPayment] = useState(state.selectedPayment);

  useEffect(() => {
    if (state.selectedPayment && state.payments.some((method) => method.id === state.selectedPayment))
      setPayment(state.selectedPayment);
  }, [state.selectedPayment, state.payments]);

  const selectPayment = (id: string) => {
    setPayment(id);
    void call("paymentMethod", { id });
  };

  return (
    <Stack spacing={2}>
      <Typography variant="h3">{t(state, "Баланс", "Balance")}</Typography>
      <Card sx={{ p: 3 }}>
        <Typography color="text.secondary">{t(state, "Доступно", "Available")}</Typography>
        <Typography variant="h2" color="primary">{state.account.balance}</Typography>
      </Card>
      <Card sx={{ p: 2.5 }}>
        <Typography sx={{ fontWeight: 800, mb: 0.5 }}>{t(state, "Пополнить баланс", "Add funds")}</Typography>
        <Typography variant="body2" color="text.secondary" sx={{ mb: 1.5 }}>{t(state, "Выберите способ оплаты", "Choose a payment method")}</Typography>
        <Stack spacing={1}>
          {state.payments.map((method) => {
            const selected = payment === method.id;
            const stars = `${method.id} ${method.name}`.toLowerCase().includes("star");
            const MethodIcon = stars ? StarsRoundedIcon : PaymentRoundedIcon;
            return (
              <ButtonBase
                key={method.id}
                onClick={() => selectPayment(method.id)}
                role="radio"
                aria-checked={selected}
                sx={{
                  width: "100%",
                  minHeight: 68,
                  px: 1.5,
                  py: 1.25,
                  gap: 1.5,
                  justifyContent: "flex-start",
                  textAlign: "left",
                  border: "1px solid",
                  borderColor: selected ? "primary.main" : "divider",
                  bgcolor: selected ? "primary.light" : "background.paper",
                  borderRadius: "2px",
                }}
              >
                <Box sx={{ width: 42, height: 42, display: "grid", placeItems: "center", borderRadius: "2px", bgcolor: selected ? "primary.main" : "var(--paradise-surface-highest)", color: selected ? "primary.contrastText" : "primary.main" }}><MethodIcon /></Box>
                <Box sx={{ flex: 1 }}>
                  <Typography sx={{ fontWeight: 750 }}>{method.name}</Typography>
                  {method.description && <Typography variant="body2" color="text.secondary">{method.description}</Typography>}
                </Box>
                <Box sx={{ width: 34, height: 34, display: "grid", placeItems: "center", borderRadius: "2px", bgcolor: selected ? "primary.main" : "var(--paradise-surface-highest)", color: selected ? "primary.contrastText" : "transparent" }}><CheckRoundedIcon fontSize="small" /></Box>
              </ButtonBase>
            );
          })}
        </Stack>

        {payment && (
          <Box sx={{ mt: 2 }}>
            <Typography sx={{ fontWeight: 750, mb: 1 }}>{t(state, "Сумма пополнения", "Top-up amount")}</Typography>
            <Stack direction="row" spacing={1} useFlexGap sx={{ flexWrap: "wrap", mb: 1.5 }}>
              {amounts.map((value) => (
                <Button key={value} variant={amount === String(value) ? "contained" : "outlined"} onClick={() => setAmount(String(value))}>{value} ₽</Button>
              ))}
            </Stack>
            <TextField label={t(state, "Сумма, ₽", "Amount, ₽")} value={amount} onChange={(event) => setAmount(event.target.value)} />
            {state.paymentStatus && <Typography sx={{ mt: 1 }} color="text.secondary">{state.paymentStatus}</Typography>}
            <Button fullWidth variant="contained" sx={{ mt: 2 }} onClick={() => void call("topup", { amount: Number(amount), paymentId: payment })}>
              {t(state, "Перейти к оплате", "Continue to payment")}
            </Button>
          </Box>
        )}
      </Card>
      <Card sx={{ p: 2.5 }}>
        <Typography sx={{ fontWeight: 800, mb: 1.5 }}>{t(state, "Промокод", "Promo code")}</Typography>
        <TextField label={t(state, "Код", "Code")} value={promo} onChange={(event) => setPromo(event.target.value)} />
        <Button sx={{ mt: 1.5 }} variant="outlined" onClick={() => void call("promo", { code: promo })}>{t(state, "Активировать", "Activate")}</Button>
      </Card>
    </Stack>
  );
}
