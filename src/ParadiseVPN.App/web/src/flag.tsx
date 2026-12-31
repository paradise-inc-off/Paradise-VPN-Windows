import { PublicRoundedIcon, StarRoundedIcon } from "./icons";
import { Box } from "@mui/material";
import { useMemo, useState } from "react";
import { resolveLocationFlag } from "./location-country";

export function LocationMark({ location }: {
  location: { automatic: boolean; name: string; flag: string; flagHint?: string | null };
}) {
  const { automatic, name, flag, flagHint } = location;
  const [failedSrc, setFailedSrc] = useState<string>();
  const flagSrc = useMemo(
    () => automatic ? undefined : resolveLocationFlag(name, flag, flagHint),
    [automatic, name, flag, flagHint],
  );
  const showFlag = flagSrc && failedSrc !== flagSrc;
  return (
    <Box
      aria-hidden
      sx={{
        width: 46,
        height: 46,
        display: "grid",
        placeItems: "center",
        borderRadius: "2px",
        flexShrink: 0,
        overflow: "hidden",
        border: "1px solid",
        borderColor: "divider",
        bgcolor: "var(--paradise-surface-highest)",
        color: automatic ? "primary.main" : "text.secondary",
      }}
    >
      {automatic ? <StarRoundedIcon /> : showFlag ? (
        <Box
          component="img"
          src={flagSrc}
          alt=""
          draggable={false}
          onError={() => setFailedSrc(flagSrc)}
          sx={{ width: 32, height: 22, objectFit: "contain", borderRadius: "2px", display: "block", boxShadow: "inset 0 0 0 1px rgba(0,0,0,0.12)" }}
        />
      ) : <PublicRoundedIcon />}
    </Box>
  );
}
