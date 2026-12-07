export function isPrivateIpv4(value: string) {
  const parts = value.trim().split(".");
  if (
    parts.length !== 4 ||
    parts.some((p) => !/^(0|[1-9]\d{0,2})$/.test(p) || Number(p) > 255)
  )
    return false;
  const [a, b] = parts.map(Number);
  return (
    a === 10 || (a === 172 && b! >= 16 && b! <= 31) || (a === 192 && b === 168)
  );
}
export function isMacAddress(value: string) {
  if (!value.trim()) return true;
  const compact = value.trim().replace(/[:-]/g, "");
  return (
    /^[0-9a-f]{12}$/i.test(compact) &&
    !/^0{12}$/.test(compact) &&
    (parseInt(compact.slice(0, 2), 16) & 1) === 0
  );
}
export function tvNameRule(value: unknown) {
  return (
    (typeof value === "string" &&
      value.trim().length > 0 &&
      value.trim().length <= 80) ||
    "Вкажи назву до 80 символів"
  );
}
