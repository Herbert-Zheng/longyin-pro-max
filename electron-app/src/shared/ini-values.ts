function escapeRegex(value: string): string {
  return value.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
}

export function readBooleanValue(text: string | undefined, key: string, fallback: boolean): boolean {
  if (!text) {
    return fallback;
  }
  const match = text.match(new RegExp(`^\\s*${escapeRegex(key)}\\s*=\\s*(true|false)\\s*$`, 'mi'));
  return match ? match[1].toLowerCase() === 'true' : fallback;
}
