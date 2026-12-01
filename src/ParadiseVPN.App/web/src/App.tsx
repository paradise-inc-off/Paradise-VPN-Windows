import { AccountBalanceWalletRoundedIcon, HomeRoundedIcon, MoreHorizRoundedIcon, PublicRoundedIcon, WorkspacePremiumRoundedIcon } from "./icons";
import { Alert, Box, ButtonBase, Slide, Snackbar, Stack, Tooltip, Typography } from "@mui/material";
import type { SlideProps } from "@mui/material/Slide";
import { useEffect, useRef, useState } from "react";
import { call } from "./bridge";
import { BrandWordmark } from "./brand";
import { t } from "./chrome";
import { BalanceScreen } from "./screens/Balance";
import { GiftsScreen } from "./screens/Gifts";
import { HomeScreen } from "./screens/Home";
import { LocationsScreen } from "./screens/Locations";
import { LoginScreen, OnboardingScreen, SplashScreen } from "./screens/Auth";
import { MoreScreen } from "./screens/More";
import { AppRoutingScreen } from "./screens/AppRouting";
import { DomainRoutingScreen } from "./screens/DomainRouting";
import { SettingsScreen } from "./screens/Settings";
import { SupportScreen } from "./screens/Support";
import { SubscriptionScreen } from "./screens/Subscription";
import type { AppState, Page } from "./types";

const pages: { id: Page; icon: typeof HomeRoundedIcon; ru: string; en: string }[] = [
  { id: "home", icon: HomeRoundedIcon, ru: "Главная", en: "Home" },
  { id: "locations", icon: PublicRoundedIcon, ru: "Локации", en: "Locations" },
  { id: "subscription", icon: WorkspacePremiumRoundedIcon, ru: "Подписка", en: "Plan" },
  { id: "balance", icon: AccountBalanceWalletRoundedIcon, ru: "Баланс", en: "Balance" },
  { id: "more", icon: MoreHorizRoundedIcon, ru: "Ещё", en: "More" },
];

function NoticeTransition(props: SlideProps) {
  return <Slide {...props} direction="up" timeout={window.matchMedia("(prefers-reduced-motion: reduce)").matches ? 0 : undefined} />;
}

const pageRank: Record<Page, number> = {
  home: 0,
  locations: 1,
  subscription: 2,
  balance: 3,
  more: 4,
  gifts: 5,
  settings: 5,
  "app-routing": 5,
  "domain-routing": 5,
  support: 5,
};

export function App({ state }: { state: AppState }) {
  const [page, setPage] = useState<Page>("home");
  const pageScroller = useRef<HTMLDivElement>(null);
  const [motion, setMotion] = useState<"forward" | "back">("forward");
  const [notice, setNotice] = useState<{ text: string; error: boolean } | null>(null);
  const [noticeOpen, setNoticeOpen] = useState(false);
  const openPage = (next: Page) => {
    setMotion(pageRank[next] >= pageRank[page] ? "forward" : "back");
    setPage(next);
    pageScroller.current?.scrollTo(0, 0);
  };
  useEffect(() => {
    if (!state.error && !state.success) return;
    if (state.screen === "login" || state.screen === "splash" || state.screen === "onboarding") return;
    setNotice({ text: state.error || state.success, error: Boolean(state.error) });
    setNoticeOpen(true);
    void call("clearNotice");
  }, [state.error, state.success, state.screen]);

  if (state.screen === "splash") return <SplashScreen />;
  if (state.screen === "onboarding") return <OnboardingScreen state={state} />;
  if (state.screen === "login") return <LoginScreen state={state} />;

  const renderDestination = (item: (typeof pages)[number]) => {
    const Icon = item.icon;
    const selected = page === item.id || (item.id === "more" && ["gifts", "settings", "app-routing", "domain-routing", "support"].includes(page));
    const label = t(state, item.ru, item.en);
    return (
      <Tooltip key={item.id} title={label} placement="right">
        <ButtonBase
          className="nav-destination"
          data-selected={selected}
          aria-label={label}
          aria-current={selected ? "page" : undefined}
          onClick={() => openPage(item.id)}
          sx={{
            width: "100%",
            minHeight: 58,
            borderRadius: "2px",
            flexDirection: "column",
            gap: 0.25,
            color: selected ? "text.primary" : "text.secondary",
          }}
        >
          <Box className="nav-pill"><Icon sx={{ fontSize: 23 }} /></Box>
          <Typography variant="caption" sx={{ maxWidth: 74, overflow: "hidden", textOverflow: "ellipsis", fontWeight: selected ? 700 : 550, lineHeight: 1.2, whiteSpace: "nowrap" }}>
            {label}
          </Typography>
        </ButtonBase>
      </Tooltip>
    );
  };

  return (
    <Box className="app-shell" sx={{ height: "100dvh", display: "grid", gridTemplateRows: "auto minmax(0, 1fr)" }}>
      <header className="app-header"><BrandWordmark /></header>
      <Stack direction="row" sx={{ height: "100%", overflow: "hidden" }}>
        <Stack component="nav" aria-label={t(state, "Разделы приложения", "App navigation")} className="nav-rail" spacing={0.5} sx={{ width: 92, py: 1.5, px: 0.75, alignItems: "center", flexShrink: 0 }}>
          {pages.map(renderDestination)}
          <Box sx={{ flex: 1 }} />
        </Stack>
        <Box ref={pageScroller} component="main" className="page-content" sx={{ flex: 1, minWidth: 0, overflow: "auto", px: 3, pb: 3, pt: 2 }}>
          <Box key={page} className="screen-view" data-motion={motion}>
            {page === "home" && <HomeScreen state={state} open={openPage} />}
            {page === "locations" && <LocationsScreen state={state} />}
            {page === "subscription" && <SubscriptionScreen state={state} open={openPage} />}
            {page === "balance" && <BalanceScreen state={state} />}
            {page === "gifts" && <GiftsScreen state={state} onBack={() => openPage("more")} />}
            {page === "more" && <MoreScreen state={state} open={openPage} />}
            {page === "settings" && <SettingsScreen state={state} onBack={() => openPage("more")} />}
            {page === "app-routing" && <AppRoutingScreen state={state} onBack={() => openPage("more")} />}
            {page === "domain-routing" && <DomainRoutingScreen state={state} onBack={() => openPage("more")} />}
            {page === "support" && <SupportScreen state={state} onBack={() => openPage("more")} />}
          </Box>
        </Box>
      </Stack>
      <Snackbar
        open={noticeOpen && notice !== null}
        autoHideDuration={3000}
        anchorOrigin={{ vertical: "bottom", horizontal: "center" }}
        slots={{ transition: NoticeTransition }}
        onClose={(_, reason) => {
          if (reason === "clickaway") return;
          setNoticeOpen(false);
        }}
      >
        <Alert
          severity={notice?.error ? "error" : "success"}
          variant="filled"
          onClose={() => setNoticeOpen(false)}
          sx={{
            width: "100%",
            alignItems: "center",
            bgcolor: notice?.error ? "error.main" : "success.main",
            color: notice?.error ? "error.contrastText" : "success.contrastText",
            borderRadius: "2px",
            "& .MuiAlert-icon": { color: "inherit" },
          }}
        >
          {notice?.text}
        </Alert>
      </Snackbar>
    </Box>
  );
}
