import { Alert, Box, Button, Card, Checkbox, LinearProgress, Dialog, DialogActions, DialogContent, DialogTitle, FormControlLabel, Stack, TextField, ToggleButton, ToggleButtonGroup, Typography } from "@mui/material";
import { useState } from "react";
import { BrandMark } from "../brand";
import { call } from "../bridge";
import { t } from "../chrome";
import type { AppState } from "../types";

export function SplashScreen() {
  return (
    <Stack className="app-shell" sx={{ minHeight: "100vh", alignItems: "center", justifyContent: "center" }} spacing={2}>
      <BrandMark size={88} />
      <Typography variant="h3">Paradise VPN</Typography>
      <LinearProgress aria-label="Paradise VPN" sx={{ width: 168 }} />
    </Stack>
  );
}

export function OnboardingScreen({ state }: { state: AppState }) {
  const cards = [
    [t(state, "Выберите маршрут", "Choose a route"), t(state, "Локация вручную или «Автоматически».", "Pick a location, or leave it on Automatic.")],
    [t(state, "Auto обходит ограничения", "Auto finds a way through"), t(state, "Если маршрут недоступен, Paradise переключится.", "Paradise switches when a route is blocked.")],
    [t(state, "Сначала можно попробовать", "Try it first"), t(state, "После входа проверим пробный период.", "After sign-in we check whether a trial is available.")],
  ];
  return (
    <Stack className="app-shell" sx={{ minHeight: "100dvh", alignItems: "center", justifyContent: "center", px: 4, py: 4 }} spacing={3}>
      <BrandMark size={72} />
      <Typography variant="h2" sx={{ textAlign: "center" }}>{t(state, "Добро пожаловать в Paradise VPN", "Welcome to Paradise VPN")}</Typography>
      <Stack direction="row" spacing={2} useFlexGap sx={{ flexWrap: "wrap", justifyContent: "center", maxWidth: 980 }}>
        {cards.map(([title, body]) => (
          <Card key={title} sx={{ p: 2.5, width: 280 }}>
            <Typography sx={{ fontWeight: 800, mb: 1 }}>{title}</Typography>
            <Typography color="text.secondary">{body}</Typography>
          </Card>
        ))}
      </Stack>
      <Button variant="contained" size="large" onClick={() => void call("onboarding")}>{t(state, "Начать", "Start")}</Button>
    </Stack>
  );
}

export function LoginScreen({ state }: { state: AppState }) {
  const [mode, setMode] = useState<"login" | "register">("login");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [name, setName] = useState("");
  const [confirm, setConfirm] = useState("");
  const [legal, setLegal] = useState(state.account.legalChecked);
  const [resetOpen, setResetOpen] = useState(false);
  const [resetEmail, setResetEmail] = useState("");
  const [resetSent, setResetSent] = useState(false);
  const [resetError, setResetError] = useState("");

  const openReset = () => {
    setResetEmail(email);
    setResetSent(false);
    setResetError("");
    setResetOpen(true);
  };

  const sendReset = async () => {
    setResetError("");
    try {
      await call("forgotPassword", { email: resetEmail });
      setResetSent(true);
    } catch (reason) {
      setResetError(reason instanceof Error ? reason.message : t(state, "Не удалось отправить ссылку", "Could not send the reset link"));
    }
  };

  return (
    <Box component="main" className="auth-layout">
      <Stack component="header" spacing={1.5}>
        <BrandMark size={88} />
        <Typography variant="h1">Paradise VPN</Typography>
        <Typography variant="h4" component="p" color="text.secondary">{t(state, "Твой райский уголок интернета", "Your little corner of internet paradise")}</Typography>
      </Stack>
      <Card sx={{ minWidth: 0, p: { xs: 2, sm: 3 } }}>
        <ToggleButtonGroup className="auth-tabs" exclusive value={mode}
          aria-label={t(state, "Вход или регистрация", "Sign in or register")}
          onChange={(_, value: typeof mode | null) => { if (value) setMode(value); }}>
          <ToggleButton value="login">{t(state, "Вход", "Sign in")}</ToggleButton>
          <ToggleButton value="register">{t(state, "Регистрация", "Register")}</ToggleButton>
        </ToggleButtonGroup>
        {state.error && <Alert severity="error" sx={{ mb: 2 }}>{state.error}</Alert>}
        {mode === "login" ? (
          <Stack component="form" spacing={2} onSubmit={(event) => { event.preventDefault(); if (!state.busy) void call("login", { email, password }); }}>
            <TextField label="E-mail" value={email} onChange={(event) => setEmail(event.target.value)} autoComplete="username" />
            <TextField label={t(state, "Пароль", "Password")} type="password" value={password} onChange={(event) => setPassword(event.target.value)} autoComplete="current-password" />
            <Button onClick={openReset} sx={{ alignSelf: "flex-end", minHeight: 36 }}>{t(state, "Забыли пароль?", "Forgot password?")}</Button>
            <Button variant="contained" type="submit" disabled={state.busy}>{t(state, "Войти", "Sign in")}</Button>
            <Button onClick={() => void call("telegram")}>{t(state, "Войти через Telegram", "Sign in with Telegram")}</Button>
          </Stack>
        ) : (
          <Stack component="form" spacing={1.5} onSubmit={(event) => { event.preventDefault(); if (!state.busy) void call("register", { name, email, password, confirm, legal }); }}>
            <TextField label={t(state, "Имя", "Name")} value={name} onChange={(event) => setName(event.target.value)} />
            <TextField label="E-mail" value={email} onChange={(event) => setEmail(event.target.value)} autoComplete="email" />
            <TextField label={t(state, "Пароль", "Password")} type="password" value={password} onChange={(event) => setPassword(event.target.value)} autoComplete="new-password" />
            <TextField label={t(state, "Повторите пароль", "Confirm password")} type="password" value={confirm} onChange={(event) => setConfirm(event.target.value)} />
            {state.account.legal && (
              <FormControlLabel control={<Checkbox checked={legal} onChange={(_, checked) => setLegal(checked)} />} label={t(state, "Я принимаю условия и политику", "I accept the terms and privacy policy")} />
            )}
            <Button variant="contained" type="submit" disabled={state.busy}>{t(state, "Создать аккаунт", "Create account")}</Button>
          </Stack>
        )}
      </Card>
      <Dialog open={resetOpen} onClose={() => setResetOpen(false)} fullWidth maxWidth="xs" aria-labelledby="reset-password-title">
        <DialogTitle id="reset-password-title">{t(state, "Сброс пароля", "Reset password")}</DialogTitle>
        <DialogContent>
          {resetSent ? (
            <Typography color="text.secondary">
              {t(
                state,
                `Откройте письмо на ${resetEmail} и перейдите по ссылке для сброса пароля. После смены пароля вернитесь в приложение и войдите снова.`,
                `Open the email at ${resetEmail} and follow the link to reset your password. After changing it, return to the app and sign in again.`,
              )}
            </Typography>
          ) : (
            <Stack spacing={1.5} sx={{ pt: 0.5 }}>
              <Typography color="text.secondary">
                {t(state, "Мы отправим письмо со ссылкой для смены пароля.", "We will send an email with a link to change your password.")}
              </Typography>
              <TextField
                autoFocus
                label="E-mail"
                value={resetEmail}
                error={Boolean(resetError)}
                helperText={resetError || " "}
                onChange={(event) => {
                  setResetEmail(event.target.value);
                  setResetError("");
                }}
                onKeyDown={(event) => {
                  if (event.key === "Enter" && resetEmail.trim()) {
                    event.preventDefault();
                    void sendReset();
                  }
                }}
              />
            </Stack>
          )}
        </DialogContent>
        <DialogActions sx={{ px: 3, pb: 2.5 }}>
          <Button onClick={() => setResetOpen(false)}>{resetSent ? t(state, "Закрыть", "Close") : t(state, "Отмена", "Cancel")}</Button>
          {!resetSent && (
            <Button variant="contained" disabled={state.busy || !resetEmail.trim()} onClick={() => void sendReset()}>
              {t(state, "Отправить ссылку", "Send reset link")}
            </Button>
          )}
        </DialogActions>
      </Dialog>
    </Box>
  );
}
