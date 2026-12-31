export type Page =
  | "home"
  | "locations"
  | "subscription"
  | "balance"
  | "gifts"
  | "more"
  | "settings"
  | "app-routing"
  | "domain-routing"
  | "support";

export interface LocationItem {
  id: string;
  name: string;
  automatic: boolean;
  flag: string;
  flagSrc: string;
  flagHint?: string | null;
  subtitle: string;
  protocol: string;
  quality: string;
  hint: string;
  latency: number | null;
  reachable: boolean;
  checked: boolean;
  pinned: boolean;
  canPin: boolean;
  selected: boolean;
}

export interface AppState {
  dark: boolean;
  useSystemAccent: boolean;
  systemAccent: string;
  english: boolean;
  screen: "splash" | "onboarding" | "login" | "shell";
  busy: boolean;
  error: string;
  success: string;
  connection: {
    state: string;
    title: string;
    subtitle: string;
    badge: string;
    action: string;
    duration: string;
    download: string;
    upload: string;
    session: string;
    tun: boolean;
    modeLabel: string;
    connected: boolean;
    transitioning: boolean;
    canConnect: boolean;
    blockedReason: string;
  };
  location: {
    id: string;
    name: string;
    automatic: boolean;
    subtitle: string;
    flag: string;
    flagSrc: string;
    flagHint?: string | null;
    protocol: string;
    quality: string;
  };
  account: {
    name: string;
    email: string;
    balance: string;
    balanceKopeks: number;
    tariff: string;
    status: string;
    time: string;
    traffic: string;
    devices: string;
    active: boolean;
    hasSubscription: boolean;
    activeLabel: string;
    autopay: boolean;
    autopayHint: string;
    trial: boolean;
    trialSummary: string;
    referral: string;
    referralMetrics: string;
    referralCode: string;
    referralLink: boolean;
    subscriptionLink: boolean;
    tickets: string;
    gifts: string;
    legal: boolean;
    legalChecked: boolean;
    locations: string;
  };
  locations: LocationItem[];
  purchaseTariffs: { id: number; name: string; description: string; devices: number; periods: { days: number; priceKopeks: number; price: string }[] }[];
  renewals: { days: number; label: string; price: string; perMonth: string; tariffPrice: string; devicePrice: string; extraDevices: number }[];
  devices: { hwid: string; name: string; os: string }[];
  deviceShop: {
    add: number;
    cost: string;
    subtitle: string;
    reduce: number;
    current: number;
    min: number;
    maxAdd: number;
    available: boolean;
    enoughBalance: boolean;
    loading: boolean;
  };
  payments: { id: string; name: string; description: string }[];
  paymentStatus: string;
  selectedPayment: string;
  tickets: { id: number; title: string; status: string; messages: string }[];
  sessionHistory: {
    startedAt: string;
    endedAt: string;
    location: string;
    durationSeconds: number;
    downloadedBytes: number;
    uploadedBytes: number;
  }[];
  gifts: {
    tab: string;
    tariff: string;
    promo: string;
    discount: string;
    period: number;
    price: string;
    button: string;
    balancePay: boolean;
    balanceLabel: string;
    enoughBalance: boolean;
    periods: { days: number; label: string; price: string }[];
    mine: { code: string; description: string; status: string }[];
  };
  settings: {
    autoStart: boolean;
    refreshOnLaunch: boolean;
    autoUpdates: boolean;
    refreshHours: number;
    dns: number;
    routing: boolean;
    routingMode: number;
    routingLabel: string;
    routingSummary: string;
    blockAdsAndTrackers: boolean;
    fragmentation: { enabled: boolean; packets: string; length: string; interval: string };
    domainsEnabled: boolean;
    domainsWhitelist: boolean;
    domains: string[];
    domainsSummary: string;
    appsSelectedCount: number;
    apps: { name: string; path: string; selected: boolean }[];
    hwid: string;
    version: string;
    runtime: string;
    diagnostics: string;
    configRefresh: string;
    accountRefresh: string;
    update: boolean;
    updatePrompt: number;
    updateNotice: string;
    canDownload: boolean;
    checking: boolean;
    latest: string;
    notes: string;
    session: string;
  };
}

export const emptyState: AppState = {
  dark: new URLSearchParams(location.search).get("theme") === "dark"
    || (!new URLSearchParams(location.search).has("theme") && matchMedia("(prefers-color-scheme: dark)").matches),
  useSystemAccent: false,
  systemAccent: "",
  english: false,
  screen: "splash",
  busy: true,
  error: "",
  success: "",
  connection: {
    state: "Disconnected",
    title: "",
    subtitle: "",
    badge: "",
    action: "",
    duration: "",
    download: "",
    upload: "",
    session: "",
    tun: true,
    modeLabel: "",
    connected: false,
    transitioning: false,
    canConnect: false,
    blockedReason: "",
  },
  location: { id: "auto", name: "Auto", automatic: true, subtitle: "", flag: "", flagSrc: "", protocol: "VLESS", quality: "" },
  account: {
    name: "",
    email: "",
    balance: "",
    balanceKopeks: 0,
    tariff: "",
    status: "",
    time: "",
    traffic: "",
    devices: "",
    active: false,
    hasSubscription: false,
    activeLabel: "",
    autopay: false,
    autopayHint: "",
    trial: false,
    trialSummary: "",
    referral: "",
    referralMetrics: "",
    referralCode: "",
    referralLink: false,
    subscriptionLink: false,
    tickets: "",
    gifts: "",
    legal: false,
    legalChecked: false,
    locations: "",
  },
  locations: [],
  purchaseTariffs: [],
  renewals: [],
  devices: [],
  deviceShop: { add: 1, cost: "", subtitle: "", reduce: 1, current: 1, min: 1, maxAdd: 20, available: true, enoughBalance: false, loading: false },
  payments: [],
  paymentStatus: "",
  selectedPayment: "",
  tickets: [],
  sessionHistory: [],
  gifts: {
    tab: "buy",
    tariff: "",
    promo: "",
    discount: "",
    period: 14,
    price: "",
    button: "",
    balancePay: true,
    balanceLabel: "",
    enoughBalance: false,
    periods: [],
    mine: [],
  },
  settings: {
    autoStart: false,
    refreshOnLaunch: true,
    autoUpdates: true,
    refreshHours: 15,
    dns: 0,
    routing: false,
    routingMode: 0,
    routingLabel: "",
    routingSummary: "",
    blockAdsAndTrackers: false,
    fragmentation: { enabled: false, packets: "tlshello", length: "100-200", interval: "10-20" },
    domainsEnabled: false,
    domainsWhitelist: false,
    domains: [],
    domainsSummary: "",
    appsSelectedCount: 0,
    apps: [],
    hwid: "",
    version: "",
    runtime: "",
    diagnostics: "",
    configRefresh: "",
    accountRefresh: "",
    update: false,
    updatePrompt: 0,
    updateNotice: "",
    canDownload: false,
    checking: false,
    latest: "",
    notes: "",
    session: "",
  },
};
