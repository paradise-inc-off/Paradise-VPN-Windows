const flagFiles = import.meta.glob<string>("../node_modules/flag-icons/flags/4x3/[a-z][a-z].svg", {
  eager: true,
  import: "default",
  query: "?url&no-inline",
});

const flagsByCode = new Map(Object.entries(flagFiles).map(([path, url]) => [path.slice(-6, -4).toUpperCase(), url]));
flagsByCode.delete("XX");

const regionalIndicatorStart = 0x1f1e6;
const names = ["en", "ru"].map(locale => new Intl.DisplayNames([locale], { type: "region", fallback: "none" }));
const countryNames = [...flagsByCode.keys()].flatMap(code =>
  names.flatMap(displayNames => {
    const name = displayNames.of(code);
    return name ? [{ code, name: normalize(name) }] : [];
  }),
).sort((a, b) => b.name.length - a.name.length);

function normalize(name: string): string {
  return name.toLowerCase().normalize("NFKD").replace(/\p{M}/gu, "").replace(/[^\p{L}\p{N}]+/gu, " ").trim();
}

function flagFromEmoji(value: string): string | undefined {
  const match = value.match(/[\u{1f1e6}-\u{1f1ff}]{2}/u)?.[0];
  if (!match) return undefined;
  return String.fromCharCode(...Array.from(match, char => (char.codePointAt(0) ?? 0) - regionalIndicatorStart + 65));
}

function flagFromCode(code: string | undefined): string | undefined {
  return code ? flagsByCode.get(code === "UK" ? "GB" : code) : undefined;
}

export function resolveLocationFlag(name: string, flag: string, flagHint?: string | null): string | undefined {
  const label = (flagHint ?? name).replace(/\[[^\]]*\]/g, " ").trim();
  const explicitFlag = flagFromCode(flagFromEmoji(label)) ?? flagFromCode(flagFromEmoji(flag));
  if (explicitFlag) return explicitFlag;

  const codeAtStart = label.match(/^([A-Z]{2})(?:$|[\s._|:/-])/)?.[1];
  const flagForPrefix = flagFromCode(codeAtStart);
  if (flagForPrefix) return flagForPrefix;

  const words = ` ${normalize(label)} `;
  const country = countryNames.find(({ name }) => words.includes(` ${name} `));
  return flagFromCode(country?.code);
}
