import icons from "../generated/icons.json";

const table = icons as Record<string, string>;

interface Props {
  name?: string;
  size?: number;
  color?: string;
  class?: string;
  title?: string;
}

/** A Lucide icon (https://lucide.dev, ISC license); a dot when the catalog names one it does not have. */
export function Icon({ name, size = 16, color, class: cls, title }: Props) {
  const inner = (name && table[name]) || '<circle cx="12" cy="12" r="4" />';
  return (
    <svg
      class={"icon" + (cls ? " " + cls : "")}
      width={size}
      height={size}
      viewBox="0 0 24 24"
      fill="none"
      stroke={color ?? "currentColor"}
      stroke-width="2"
      stroke-linecap="round"
      stroke-linejoin="round"
      aria-hidden={title ? undefined : "true"}
      role={title ? "img" : undefined}
      dangerouslySetInnerHTML={{ __html: (title ? `<title>${title.replace(/[<&>]/g, "")}</title>` : "") + inner }}
    />
  );
}

/** The Strand mark (branding/strand-mark.svg). */
export function BrandMark({ size = 24 }: { size?: number }) {
  return (
    <svg width={size} height={size} viewBox="0 0 32 32" aria-hidden="true">
      <defs>
        <linearGradient id="strand-bg" x1="0" y1="0" x2="1" y2="1">
          <stop offset="0" stop-color="#6A4CCB" />
          <stop offset="1" stop-color="#4B3196" />
        </linearGradient>
      </defs>
      <rect width="32" height="32" rx="7.7" fill="url(#strand-bg)" />
      <path d="M12.6 10.4H19.4M12.6 21.6H19.4" stroke="#A78BFA" stroke-width="1.6" stroke-linecap="round" opacity=".55" />
      <path d="M10.4 8.2C12.6 5.2 21.6 5.4 21.6 10.4C21.6 15.6 10.4 16.4 10.4 21.6C10.4 26.6 19.4 26.8 21.6 23.8" fill="none" stroke="#A78BFA" stroke-width="2.7" stroke-linecap="round" opacity=".6" />
      <path d="M21.6 8.2C19.4 5.2 10.4 5.4 10.4 10.4C10.4 15.6 21.6 16.4 21.6 21.6C21.6 26.6 12.6 26.8 10.4 23.8" fill="none" stroke="#FFFFFF" stroke-width="3.4" stroke-linecap="round" />
      <circle cx="21.6" cy="8.2" r="2.1" fill="#FFFFFF" />
      <circle cx="16" cy="16" r="1.55" fill="#4B3196" stroke="#FFFFFF" stroke-width="1.2" />
      <circle cx="10.4" cy="23.8" r="2.1" fill="#FFFFFF" />
    </svg>
  );
}
