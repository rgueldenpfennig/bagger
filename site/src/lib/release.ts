/** The game release the site serves at /play/, as written by scripts/fetch-game.mjs. */
export interface Release {
  /** SemVer without the leading "v", e.g. "0.2.0". */
  version: string;
  /** The Git tag, e.g. "v0.2.0". */
  tag: string;
  /** ISO 8601 time the release was published. */
  publishedAt: string;
  /** The release page with its notes. */
  url: string;
}

// A glob import yields nothing (instead of failing to resolve) when the file is missing, so the error below
// can say how to fix it.
const files = import.meta.glob<Release>('../data/release.json', { eager: true, import: 'default' });

/** The latest release, fetched before every build. */
export function getRelease(): Release {
  const release = files['../data/release.json'];
  if (release === undefined) {
    throw new Error('src/data/release.json is missing: run `npm run fetch-game` (part of `npm run build`).');
  }
  return release;
}

/** The release date in the reader's language, e.g. "8 December 2026" or "8. Dezember 2026". */
export function formatReleaseDate(release: Release, locale: string): string {
  return new Intl.DateTimeFormat(locale === 'en' ? 'en-GB' : locale, { dateStyle: 'long', timeZone: 'UTC' }).format(
    new Date(release.publishedAt),
  );
}
