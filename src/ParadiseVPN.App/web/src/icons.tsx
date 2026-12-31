import {
  AppWindow,
  ArrowClockwise,
  ArrowLeft,
  Article,
  Bug,
  CaretDown,
  CaretRight,
  CellSignalFull,
  ChatCircle,
  CloudSlash,
  Check,
  Clock,
  Copy,
  CreditCard,
  Crown,
  Devices,
  DotsThree,
  DownloadSimple,
  WarningCircle,
  FolderOpen,
  Gauge,
  Gear,
  Gift,
  Globe,
  Headset,
  House,
  Lightning,
  Link,
  Lock,
  MagnifyingGlass,
  Minus,
  Moon,
  Palette,
  PaperPlaneTilt,
  Plus,
  Power,
  PushPin,
  Rocket,
  SealCheck,
  Shield,
  ShieldCheck,
  SignOut,
  Sparkle,
  Square,
  SquareSplitHorizontal,
  Star,
  TelegramLogo,
  Trash,
  User,
  UserCircle,
  Wallet,
  X,
  type Icon as PhosphorIcon,
} from "@phosphor-icons/react";
import type { CSSProperties, JSX } from "react";

type IconSx = CSSProperties & { fontSize?: number | string };

export type AppIcon = (props: { fontSize?: "small" | "medium" | "inherit"; sx?: IconSx; color?: string; weight?: "regular" | "fill" }) => JSX.Element;

function iconColor(color?: string) {
  switch (color) {
    case "primary":
      return "var(--mui-palette-primary-main)";
    case "error":
      return "var(--mui-palette-error-main)";
    case "disabled":
      return "var(--mui-palette-action-disabled)";
    case "action":
    case "inherit":
      return "currentColor";
    default:
      return color;
  }
}

function icon(Glyph: PhosphorIcon): AppIcon {
  return function GlyphIcon({ fontSize, sx, color, weight = "regular" }) {
    const fromSx = typeof sx?.fontSize === "number" ? sx.fontSize : undefined;
    const size = fromSx ?? (fontSize === "small" ? 20 : 22);
    const style = { ...(sx ?? {}) };
    delete style.fontSize;
    return <Glyph size={size} weight={weight} color={iconColor(color)} style={style} />;
  };
}

export const AccountBalanceWalletRoundedIcon = icon(Wallet);
export const AddRoundedIcon = icon(Plus);
export const AppsRoundedIcon = icon(AppWindow);
export const ArrowBackRoundedIcon = icon(ArrowLeft);
export const ArticleRoundedIcon = icon(Article);
export const AutoAwesomeRoundedIcon = icon(Sparkle);
export const BoltRoundedIcon = icon(Lightning);
export const BugReportRoundedIcon = icon(Bug);
export const CardGiftcardRoundedIcon = icon(Gift);
export const CheckRoundedIcon = icon(Check);
export const ChevronRightRoundedIcon = icon(CaretRight);
export const CloseRoundedIcon = icon(X);
export const CloudOffRoundedIcon = icon(CloudSlash);
export const ContentCopyRoundedIcon = icon(Copy);
export const CropSquareRoundedIcon = icon(Square);
export const DarkModeRoundedIcon = icon(Moon);
export const ColorLensRoundedIcon = icon(Palette);
export const DeleteOutlineRoundedIcon = icon(Trash);
export const DevicesRoundedIcon = icon(Devices);
export const ErrorOutlineRoundedIcon = icon(WarningCircle);
export const ExpandMoreRoundedIcon = icon(CaretDown);
export const FolderOpenRoundedIcon = icon(FolderOpen);
export const ForumRoundedIcon = icon(ChatCircle);
export const FragmentationIcon = icon(SquareSplitHorizontal);
export const HomeRoundedIcon = icon(House);
export const HorizontalRuleRoundedIcon = icon(Minus);
export const LanguageRoundedIcon = icon(Globe);
export const LinkRoundedIcon = icon(Link);
export const LockRoundedIcon = icon(Lock);
export const LogoutRoundedIcon = icon(SignOut);
export const ManageAccountsRoundedIcon = icon(UserCircle);
export const MoreHorizRoundedIcon = icon(DotsThree);
export const NetworkCheckRoundedIcon = icon(CellSignalFull);
export const PaymentRoundedIcon = icon(CreditCard);
export const PersonRoundedIcon = icon(User);
export const PowerSettingsNewRoundedIcon = icon(Power);
export const PrivacyTipRoundedIcon = icon(Shield);
export const PublicRoundedIcon = icon(Globe);
export const PushPinRoundedIcon = icon(PushPin);
export const RefreshRoundedIcon = icon(ArrowClockwise);
export const RemoveRoundedIcon = icon(Minus);
export const RocketLaunchRoundedIcon = icon(Rocket);
export const ScheduleRoundedIcon = icon(Clock);
export const SearchRoundedIcon = icon(MagnifyingGlass);
export const SendRoundedIcon = icon(PaperPlaneTilt);
export const SettingsRoundedIcon = icon(Gear);
export const SpeedRoundedIcon = icon(Gauge);
export const StarRoundedIcon = icon(Star);
export const StarsRoundedIcon = icon(Star);
export const SupportAgentRoundedIcon = icon(Headset);
export const SyncRoundedIcon = icon(ArrowClockwise);
export const SystemUpdateRoundedIcon = icon(DownloadSimple);
export const TelegramIcon = icon(TelegramLogo);
export const VerifiedUserRoundedIcon = icon(ShieldCheck);
export const WorkspacePremiumRoundedIcon = icon(Crown);
export const SealIcon = icon(SealCheck);
