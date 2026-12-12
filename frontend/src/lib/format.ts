const DHAKA_TZ = "Asia/Dhaka";

export function formatTaka(amount: number): string {
  return `৳${Math.round(amount).toLocaleString("en-US")}`;
}

export function formatDateTime(utcIso: string): string {
  const date = new Date(utcIso);
  return new Intl.DateTimeFormat("en-GB", {
    timeZone: DHAKA_TZ,
    day: "2-digit",
    month: "short",
    year: "numeric",
    hour: "2-digit",
    minute: "2-digit",
    hour12: true,
  }).format(date);
}

export function formatDate(utcIso: string): string {
  return new Intl.DateTimeFormat("en-GB", {
    timeZone: DHAKA_TZ,
    day: "2-digit",
    month: "short",
    year: "numeric",
  }).format(new Date(utcIso));
}

export function formatPercent(value: number): string {
  return `${Number.parseFloat(value.toString()).toString()}%`;
}

/** Returns today's calendar date in Asia/Dhaka as YYYY-MM-DD (independent of browser tz). */
export function todayDhaka(): string {
  const parts = new Intl.DateTimeFormat("en-CA", {
    timeZone: DHAKA_TZ,
    year: "numeric",
    month: "2-digit",
    day: "2-digit",
  }).formatToParts(new Date());
  const get = (type: string) => parts.find((p) => p.type === type)?.value ?? "";
  return `${get("year")}-${get("month")}-${get("day")}`;
}

/**
 * Converts a <input type="datetime-local"> value (a Dhaka wall-clock time) to a UTC ISO string.
 * Bangladesh is a fixed UTC+6 offset, so we append the offset explicitly.
 */
export function dhakaInputToUtcIso(value: string): string {
  const trimmed = value.length >= 16 ? value.slice(0, 16) : value;
  return new Date(`${trimmed}:00+06:00`).toISOString();
}

export function newIdempotencyKey(): string {
  if (typeof crypto !== "undefined" && "randomUUID" in crypto) {
    return crypto.randomUUID();
  }
  return `${Date.now()}-${Math.random().toString(16).slice(2)}`;
}
