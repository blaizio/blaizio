// The two readings of the theme, and nothing else: the persisted preference and what is on
// screen. ts/theme.ts builds its switching on these. They are also their own module because
// importing theme.ts has an effect (it starts following the OS preference, and from then on
// toggles the `dark` class when the OS flips), and a reading must not: ThemeService reads the
// theme once at startup, on every app with a Blaizio provider at its root, including the ones
// that never use these knobs and manage `dark` themselves.

export const THEME_KEY = 'blaizio-theme';

export function read(key: string): string | null {
  try {
    return localStorage.getItem(key);
  } catch {
    return null; // storage unavailable (privacy mode) - markup defaults win
  }
}

/** The persisted preference: 'light' | 'dark' | 'system' (the default when nothing is stored). */
export function getTheme(): string {
  const persisted = read(THEME_KEY);
  return persisted === 'light' || persisted === 'dark' ? persisted : 'system';
}

/** What is actually on screen right now: 'light' | 'dark' ('system' resolved against the OS). */
export function getResolvedTheme(): string {
  return document.documentElement.classList.contains('dark') ? 'dark' : 'light';
}

/** Both readings in one call: [preference, on screen]. */
export function getThemeState(): [string, string] {
  return [getTheme(), getResolvedTheme()];
}
