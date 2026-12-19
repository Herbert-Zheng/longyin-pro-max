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

export function readSectionBooleanValue(
  text: string | undefined,
  sectionName: string,
  key: string
): boolean | undefined {
  if (!text) {
    return undefined;
  }
  let inSection = false;
  for (const rawLine of text.split(/\r?\n/)) {
    const line = rawLine.trim();
    const sectionMatch = line.match(/^\[([^\]]+)\]$/);
    if (sectionMatch) {
      inSection = sectionMatch[1].trim().toLowerCase() === sectionName.toLowerCase();
      continue;
    }
    if (!inSection || line.startsWith('#') || line.startsWith(';')) {
      continue;
    }
    const keyMatch = line.match(/^([^=]+?)\s*=\s*(true|false)\s*(?:[#;].*)?$/i);
    if (keyMatch && keyMatch[1].trim().toLowerCase() === key.toLowerCase()) {
      return keyMatch[2].toLowerCase() === 'true';
    }
  }
  return undefined;
}
