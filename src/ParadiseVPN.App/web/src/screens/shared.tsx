import { ArrowBackRoundedIcon, ChevronRightRoundedIcon, ExpandMoreRoundedIcon, type AppIcon } from "../icons";
import { alpha, Box, ButtonBase, Card, Collapse, IconButton, Stack, Typography } from "@mui/material";
import type { ReactNode } from "react";

export function DetailHeader({ title, subtitle, backLabel, onBack }: { title: string; subtitle?: string; backLabel: string; onBack: () => void }) {
  return (
    <Stack direction="row" spacing={1.5} sx={{ alignItems: "center", mb: 2.5 }}>
      <IconButton onClick={onBack} aria-label={backLabel}><ArrowBackRoundedIcon /></IconButton>
      <Box>
        <Typography component="h1" variant="h3">{title}</Typography>
        {subtitle && <Typography color="text.secondary">{subtitle}</Typography>}
      </Box>
    </Stack>
  );
}

export function ExpandableSettingsRow({ icon: Icon, title, subtitle, expanded, onChange, children }: {
  icon: AppIcon;
  title: string;
  subtitle?: string;
  expanded: boolean;
  onChange: () => void;
  children: ReactNode;
}) {
  return (
    <Box sx={{ borderBottom: "1px solid", borderColor: "divider", "&:last-child": { borderBottom: 0 } }}>
      <ButtonBase
        onClick={onChange}
        aria-expanded={expanded}
        sx={{ width: "100%", minHeight: 72, px: 2, py: 1.25, gap: 1.5, justifyContent: "flex-start", textAlign: "left", borderRadius: 0 }}
      >
        <Box sx={{ width: 46, height: 46, borderRadius: "2px", display: "grid", placeItems: "center", flexShrink: 0, color: "primary.main", bgcolor: "var(--paradise-surface-highest)" }}>
          <Icon fontSize="small" />
        </Box>
        <Box sx={{ minWidth: 0, flex: 1 }}>
          <Typography sx={{ fontWeight: 680 }}>{title}</Typography>
          {subtitle && <Typography variant="body2" color="text.secondary" sx={{ mt: 0.2 }}>{subtitle}</Typography>}
        </Box>
        <ExpandMoreRoundedIcon color="action" sx={{ transform: expanded ? "rotate(0deg)" : "rotate(-90deg)", transition: "transform 220ms cubic-bezier(0.2, 0, 0, 1)" }} />
      </ButtonBase>
      <Collapse in={expanded} timeout={{ enter: 240, exit: 160 }} unmountOnExit>
        <Box sx={{ px: 2, pb: 2 }}>{children}</Box>
      </Collapse>
    </Box>
  );
}

export function SettingsGroup({ title, children }: { title: string; children: ReactNode }) {
  return (
    <Stack spacing={1}>
      <Stack direction="row" spacing={1} sx={{ alignItems: "center", pl: 0.75 }}>
        <Box sx={{ width: 14, height: 2, borderRadius: "2px", bgcolor: "primary.main" }} />
        <Typography variant="overline" color="primary.main" sx={{ fontSize: 11, lineHeight: 1.4 }}>{title}</Typography>
      </Stack>
      <Card sx={{ overflow: "hidden", backgroundColor: "background.paper" }}>{children}</Card>
    </Stack>
  );
}

export function SettingsRow({ icon: Icon, title, subtitle, trailing, onClick, danger = false }: {
  icon: AppIcon;
  title: string;
  subtitle?: ReactNode;
  trailing?: ReactNode;
  onClick?: () => void;
  danger?: boolean;
}) {
  const content = (
    <>
      <Box sx={(theme) => ({
        width: 46,
        height: 46,
        borderRadius: "2px",
        display: "grid",
        placeItems: "center",
        flexShrink: 0,
        color: danger ? "error.main" : "primary.main",
        bgcolor: danger ? alpha(theme.palette.error.main, 0.12) : "var(--paradise-surface-highest)",
      })}>
        <Icon fontSize="small" />
      </Box>
      <Box sx={{ minWidth: 0, flex: 1 }}>
        <Typography sx={{ fontWeight: 680, color: danger ? "error.main" : "text.primary" }}>{title}</Typography>
        {subtitle && <Typography variant="body2" color="text.secondary" sx={{ mt: 0.2, whiteSpace: "pre-line" }}>{subtitle}</Typography>}
      </Box>
      {trailing ?? (onClick ? <ChevronRightRoundedIcon color="action" /> : null)}
    </>
  );

  return onClick ? (
    <ButtonBase
      onClick={onClick}
      sx={{ width: "100%", minHeight: 72, px: 2, py: 1.25, gap: 1.5, justifyContent: "flex-start", textAlign: "left", borderRadius: 0, borderBottom: "1px solid", borderColor: "divider", "&:last-child": { borderBottom: 0 } }}
    >
      {content}
    </ButtonBase>
  ) : (
    <Stack direction="row" sx={{ minHeight: 72, px: 2, py: 1.25, gap: 1.5, alignItems: "center", borderBottom: "1px solid", borderColor: "divider", "&:last-child": { borderBottom: 0 } }}>
      {content}
    </Stack>
  );
}
