import { alpha, createTheme, darken, getContrastRatio, lighten } from "@mui/material/styles";

const schemes = {
  light: {
    primaryContainer: "#E9DCD0",
    surface: "#F4EEE5", surfaceLow: "#ECE6DC", surfaceHigh: "#FAF5ED", surfaceHighest: "#E3DBCE",
    onSurface: "#27211D", onSurfaceVariant: "#5D554D", outline: "#A79C8D",
  },
  dark: {
    primaryContainer: "#261D18",
    surface: "#050505", surfaceLow: "#100F0E", surfaceHigh: "#151311", surfaceHighest: "#211F1D",
    onSurface: "#D5CCC1", onSurfaceVariant: "#ACA59C", outline: "#49433D",
  },
} as const;

const displayFont = '"Fraunces", "Literata", Georgia, serif';
const interfaceFont = '"Space Grotesk", "Onest", "Segoe UI", sans-serif';
const brandAccent = "#C2491C";
const statusColors = {
  success: { main: "#63866A", contrastText: "#100F0E" },
  warning: { main: "#B38242", contrastText: "#100F0E" },
  error: { main: "#BF6262", contrastText: "#100F0E" },
} as const;
const radius = 2;

export function createParadiseTheme(dark: boolean, systemAccent?: string) {
  const colors = dark ? schemes.dark : schemes.light;
  const accent = systemAccent && /^#[\da-f]{6}$/i.test(systemAccent) ? systemAccent : brandAccent;
  const active = accent === brandAccent ? brandAccent
    : getContrastRatio(accent, colors.surfaceLow) >= 5 ? accent
    : dark ? lighten(accent, 0.66) : darken(accent, 0.65);
  const activeContainer = accent === brandAccent ? colors.primaryContainer : alpha(active, 0.14);
  const thumb = getContrastRatio(accent, "#FAF9F6") >= 3 ? "#FAF9F6" : "#100F0E";

  return createTheme({
    cssVariables: true,
    palette: {
      mode: dark ? "dark" : "light",
      primary: { main: active, contrastText: colors.surface, light: activeContainer },
      secondary: { main: colors.onSurface, contrastText: colors.surface },
      ...statusColors,
      background: {
        default: colors.surface,
        paper: colors.surfaceLow,
      },
      text: {
        primary: colors.onSurface,
        secondary: colors.onSurfaceVariant,
      },
      divider: colors.outline,
      action: {
        hover: alpha(colors.onSurface, 0.08),
        selected: colors.surfaceHighest,
        focus: alpha(active, 0.18),
      },
    },
    shape: { borderRadius: radius },
    typography: {
      fontFamily: interfaceFont,
      h1: { fontFamily: displayFont, fontWeight: 450, letterSpacing: "-0.035em", fontSize: "clamp(2.35rem, 5vw, 3.75rem)", lineHeight: 1.05 },
      h2: { fontFamily: displayFont, fontWeight: 450, letterSpacing: "-0.03em", fontSize: "clamp(2rem, 4vw, 3rem)", lineHeight: 1.1 },
      h3: { fontFamily: displayFont, fontWeight: 450, letterSpacing: "-0.025em", fontSize: "2rem", lineHeight: 1.18 },
      h4: { fontFamily: displayFont, fontWeight: 450, letterSpacing: "-0.02em" },
      h5: { fontWeight: 560, letterSpacing: "-0.01em" },
      h6: { fontWeight: 560 },
      body1: { lineHeight: 1.5 },
      body2: { lineHeight: 1.45 },
      button: { fontWeight: 620, textTransform: "none", letterSpacing: "0.01em" },
      overline: { fontWeight: 650, letterSpacing: "0.08em" },
    },
    components: {
      MuiCssBaseline: {
        styleOverrides: {
          ":root": {
            "--paradise-accent": accent,
            "--paradise-on-accent": getContrastRatio(accent, "#FFFFFF") >= 4.5 ? "#FFFFFF" : "#000000",
            "--paradise-primary-container": activeContainer,
            "--paradise-on-primary-container": active,
            "--paradise-secondary-container": colors.surfaceHighest,
            "--paradise-on-secondary-container": colors.onSurface,
            "--paradise-surface": colors.surface,
            "--paradise-surface-low": colors.surfaceLow,
            "--paradise-surface-high": colors.surfaceHigh,
            "--paradise-surface-highest": colors.surfaceHighest,
            "--paradise-on-surface": colors.onSurface,
            "--paradise-on-surface-variant": colors.onSurfaceVariant,
            "--paradise-outline": colors.outline,
          },
          html: { minWidth: 480, minHeight: 300 },
          body: {
            minWidth: 480,
            minHeight: 300,
            backgroundColor: colors.surface,
            color: colors.onSurface,
          },
          "::selection": {
            backgroundColor: activeContainer,
            color: active,
          },
          "*": { boxSizing: "border-box" },
          "*::-webkit-scrollbar": { width: 12, height: 12 },
          "*::-webkit-scrollbar-track": { background: "transparent" },
          "*::-webkit-scrollbar-thumb": {
            border: "4px solid transparent",
            borderRadius: radius,
            background: `${alpha(colors.outline, 0.5)} padding-box`,
          },
          "*::-webkit-scrollbar-thumb:hover": {
            background: `${alpha(colors.outline, 0.85)} padding-box`,
          },
          "@media (prefers-reduced-motion: reduce)": {
            "*, *::before, *::after": {
              animationDuration: "0.01ms !important",
              animationIterationCount: "1 !important",
              transitionDuration: "0.01ms !important",
            },
          },
        },
      },
      MuiButtonBase: {
        styleOverrides: {
          root: {
            "&.Mui-focusVisible": {
              outline: `2px solid ${active}`,
              outlineOffset: 2,
            },
          },
        },
      },
      MuiButton: {
        defaultProps: { disableElevation: true },
        styleOverrides: {
          root: {
            borderRadius: radius,
            minHeight: 48,
            paddingInline: 20,
            transition: "transform 180ms cubic-bezier(0.2, 0, 0, 1), background-color 180ms cubic-bezier(0.2, 0, 0, 1)",
            "&:active": { transform: "scale(0.98)" },
            "&.MuiButton-contained.MuiButton-colorPrimary": {
              color: colors.surface,
              backgroundColor: colors.onSurface,
              border: `1px solid ${colors.outline}`,
              "&:hover": { backgroundColor: colors.onSurfaceVariant },
              "&.Mui-disabled": { color: colors.onSurfaceVariant, backgroundColor: colors.surfaceHighest },
            },
          },
          outlined: {
            borderColor: colors.outline,
            "&.MuiButton-colorPrimary": { color: colors.onSurface },
            "&:hover": {
              borderColor: colors.outline,
              backgroundColor: alpha(colors.onSurface, 0.06),
            },
          },
          text: { "&:hover": { backgroundColor: alpha(active, 0.1) } },
        },
      },
      MuiIconButton: {
        styleOverrides: {
          root: {
            width: 44,
            height: 44,
            borderRadius: radius,
            backgroundColor: colors.surfaceHigh,
            transition: "transform 180ms cubic-bezier(0.2, 0, 0, 1), background-color 180ms cubic-bezier(0.2, 0, 0, 1)",
            "&:hover": { backgroundColor: colors.surfaceHighest },
            "&:active": { transform: "scale(0.98)" },
            ".MuiAlert-action &": {
              width: 36,
              height: 36,
              borderRadius: radius,
              backgroundColor: "transparent",
              color: "inherit",
              "&:hover": { backgroundColor: alpha(colors.onSurface, 0.12) },
              "&:active": { transform: "none" },
            },
          },
        },
      },
      MuiCard: {
        styleOverrides: {
          root: {
            borderRadius: radius,
            backgroundColor: colors.surfaceLow,
            backgroundImage: "none",
            border: `1px solid ${colors.outline}`,
            boxShadow: "none",
            backdropFilter: "none",
            transition: "transform 180ms cubic-bezier(0.2, 0, 0, 1), border-color 180ms cubic-bezier(0.2, 0, 0, 1), background-color 180ms cubic-bezier(0.2, 0, 0, 1)",
            "&[role='button']:hover": {
              backgroundColor: colors.surfaceHigh,
              borderColor: active,
            },
            "&[role='button']:active": { transform: "scale(0.98)", backgroundColor: colors.surfaceHighest },
          },
        },
      },
      MuiPaper: { styleOverrides: { root: { backgroundImage: "none" } } },
      MuiMenu: { styleOverrides: { paper: { border: `1px solid ${colors.outline}` } } },
      MuiChip: {
        styleOverrides: {
          root: { minHeight: 30, borderRadius: radius, fontWeight: 580 },
          outlined: {
            borderColor: alpha(colors.outline, 0.45),
            backgroundColor: colors.surfaceHigh,
          },
          colorPrimary: {
            backgroundColor: activeContainer,
            color: active,
          },
        },
      },
      MuiTextField: { defaultProps: { variant: "outlined", fullWidth: true } },
      MuiOutlinedInput: {
        styleOverrides: {
          root: {
            borderRadius: radius,
            backgroundColor: colors.surfaceLow,
            "&:hover .MuiOutlinedInput-notchedOutline": { borderColor: colors.outline },
            "&.Mui-focused .MuiOutlinedInput-notchedOutline": { borderWidth: 2 },
          },
          notchedOutline: { borderColor: alpha(colors.outline, 0.58) },
        },
      },
      MuiDialog: {
        styleOverrides: {
          paper: {
            borderRadius: radius,
            backgroundColor: colors.surfaceHigh,
            border: `1px solid ${colors.outline}`,
            boxShadow: `0 24px 80px ${alpha("#000000", 0.28)}`,
          },
        },
      },
      MuiToggleButtonGroup: {
        styleOverrides: {
          root: { padding: 2, gap: 2, borderRadius: radius, backgroundColor: colors.surfaceLow, border: `1px solid ${colors.outline}` },
        },
      },
      MuiToggleButton: {
        styleOverrides: {
          root: {
            minHeight: 40,
            minWidth: 92,
            border: 0,
            borderRadius: radius,
            color: colors.onSurfaceVariant,
            textTransform: "none",
            fontWeight: 620,
            "&.Mui-selected": {
              backgroundColor: activeContainer,
              color: active,
              "&:hover": { backgroundColor: activeContainer },
            },
          },
        },
      },
      MuiTabs: {
        styleOverrides: {
          root: { minHeight: 48 },
          indicator: { height: 3, borderRadius: radius },
        },
      },
      MuiTab: {
        styleOverrides: {
          root: { minHeight: 48, borderRadius: radius, textTransform: "none", fontWeight: 620 },
        },
      },
      MuiSwitch: {
        styleOverrides: {
          root: { width: 56, height: 48, padding: 0, alignItems: "center", overflow: "visible", flexShrink: 0 },
          switchBase: {
            padding: "12px 4px",
            color: "#FAF9F6",
            "&.Mui-checked": {
              transform: "translateX(24px)",
              color: thumb,
              "& + .MuiSwitch-track": { opacity: 1, backgroundColor: accent },
            },
            "&.Mui-disabled": { opacity: 0.38 },
          },
          thumb: { width: 24, height: 24, borderRadius: radius, boxShadow: "none" },
          track: {
            height: 32, opacity: 1, borderRadius: radius,
            backgroundColor: dark ? colors.outline : colors.onSurfaceVariant,
          },
        },
      },
      MuiTooltip: {
        styleOverrides: {
          tooltip: {
            borderRadius: radius,
            backgroundColor: colors.onSurface,
            color: colors.surface,
            fontSize: 12,
          },
        },
      },
      MuiAlert: {
        styleOverrides: {
          root: {
            alignItems: "center",
            borderRadius: radius,
            minHeight: 52,
            padding: "4px 8px 4px 16px",
          },
          icon: { padding: 0, marginRight: 12, alignItems: "center" },
          message: { padding: "8px 0" },
          action: { padding: 0, marginRight: 0, alignItems: "center" },
        },
      },
      MuiSnackbar: {
        defaultProps: { anchorOrigin: { vertical: "bottom", horizontal: "left" } },
        styleOverrides: {
          root: { bottom: 24 },
        },
      },
    },
  });
}
