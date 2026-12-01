import { Box } from "@mui/material";

export function BrandMark({ size = 32 }: { size?: number }) {
  return <Box component="span" aria-hidden="true" className="brand-mark" sx={{ width: size, height: size }} />;
}

export function BrandWordmark() {
  return (
    <div className="brand-wordmark" aria-label="Paradise VPN" role="img">
      <BrandMark size={28} />
      <span>paradise <sup>VPN</sup></span>
    </div>
  );
}
