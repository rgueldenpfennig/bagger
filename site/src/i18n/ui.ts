/** The site's languages, by their Astro locale, with their own names for the language switch. */
export const languages = { en: 'English', de: 'Deutsch' } as const;

export type Lang = keyof typeof languages;

export const defaultLang: Lang = 'en';

const en = {
  'site.title': 'Bagger – the excavator game for your browser',
  'site.description':
    'Bagger is a free 3D excavator game that runs in your browser. Drive a real-looking excavator, work its boom, stick and bucket, and learn how real excavators work.',
  'nav.skip': 'Skip to content',
  'nav.language': 'Language',
  'hero.tagline': 'Dig in and learn how real excavators work.',
  'hero.intro':
    'Bagger is a 3D excavator game that runs right in your browser. Take the controls of a real-looking machine and move it the way real operators do.',
  'hero.play': 'Play now',
  'hero.playNote': 'Free. Nothing to install, no account.',
  'screenshot.alt':
    'A yellow tracked excavator with its arm raised stands on wide, flat, checkered ground under a blue sky.',
  'screenshot.caption': 'Free play: a tracked excavator on the test ground.',
  'release.heading': 'Latest version',
  'release.version': 'Version {version}',
  'release.date': 'released on {date}',
  'release.notes': 'Read the release notes',
  'about.heading': 'What is Bagger?',
  'about.realistic':
    'Bagger is set on realistic construction sites. The machines, their parts and the way they move are modelled on real excavators, so you learn how they work while you play: tracks or wheels, the house that swings around, and the boom, stick and bucket that dig.',
  'about.growing':
    'The game grows step by step. Today you can drive the excavator, operate its arm and try other machines and tools in the garage. Construction sites with real jobs, such as digging trenches and loading trucks, are on the way.',
  'how.heading': 'How to play',
  'how.drive': 'Drive and turn with W, A, S and D.',
  'how.arm': 'Raise and lower the boom with ↑ and ↓, and move the stick in and out with ← and →.',
  'how.swing': 'Swing the house with Q and E. All movements work at the same time, just like on a real excavator.',
  'how.more': 'C switches to the cab view, M opens the garage and Escape pauses the game.',
  'how.keys': 'All keys are listed in the README on GitHub.',
  'needs.heading': 'What you need',
  'needs.browser': 'A current browser with WebGL2, such as Chrome, Edge, Firefox or Safari.',
  'needs.keyboard': 'A keyboard: for now Bagger is played on a desktop or laptop computer.',
  'needs.planned': 'Gamepad and touch controls for tablets and phones are planned.',
  'needs.privacy': 'No cookies, no tracking, no ads. The game keeps your settings in your own browser.',
  'footer.source': 'Bagger is open source.',
  'footer.github': 'Bagger on GitHub',
  'footer.releases': 'All releases',
} as const;

/** Every language has every text: a missing or extra key fails `astro check`. */
type Texts = { readonly [K in keyof typeof en]: string };

const de: Texts = {
  'site.title': 'Bagger – das Baggerspiel für deinen Browser',
  'site.description':
    'Bagger ist ein kostenloses 3D-Baggerspiel, das in deinem Browser läuft. Fahre einen echt wirkenden Bagger, bewege Ausleger, Stiel und Löffel und lerne, wie echte Bagger funktionieren.',
  'nav.skip': 'Zum Inhalt springen',
  'nav.language': 'Sprache',
  'hero.tagline': 'Pack an und lerne, wie echte Bagger funktionieren.',
  'hero.intro':
    'Bagger ist ein 3D-Baggerspiel, das direkt in deinem Browser läuft. Übernimm die Steuerung einer echt wirkenden Maschine und bewege sie so, wie es echte Baggerfahrer tun.',
  'hero.play': 'Jetzt spielen',
  'hero.playNote': 'Kostenlos. Ohne Installation, ohne Konto.',
  'screenshot.alt':
    'Ein gelber Kettenbagger mit angehobenem Arm steht auf einer weiten, flachen, karierten Fläche unter blauem Himmel.',
  'screenshot.caption': 'Freies Spiel: ein Kettenbagger auf dem Testgelände.',
  'release.heading': 'Aktuelle Version',
  'release.version': 'Version {version}',
  'release.date': 'veröffentlicht am {date}',
  'release.notes': 'Versionshinweise lesen',
  'about.heading': 'Was ist Bagger?',
  'about.realistic':
    'Bagger spielt auf realistischen Baustellen. Die Maschinen, ihre Teile und ihre Bewegungen sind echten Baggern nachempfunden, so lernst du beim Spielen, wie sie funktionieren: Ketten oder Räder, der Oberwagen, der sich dreht, und Ausleger, Stiel und Löffel, die graben.',
  'about.growing':
    'Das Spiel wächst Schritt für Schritt. Heute kannst du den Bagger fahren, seinen Arm bedienen und in der Garage andere Maschinen und Werkzeuge ausprobieren. Baustellen mit echten Aufträgen, etwa Gräben ausheben und Lkw beladen, sind in Arbeit.',
  'how.heading': 'So wird gespielt',
  'how.drive': 'Fahren und lenken mit W, A, S und D.',
  'how.arm': 'Den Ausleger hebst und senkst du mit ↑ und ↓, den Stiel bewegst du mit ← und → ein und aus.',
  'how.swing':
    'Den Oberwagen drehst du mit Q und E. Alle Bewegungen gehen gleichzeitig, genau wie bei einem echten Bagger.',
  'how.more': 'C wechselt in die Kabine, M öffnet die Garage und Escape pausiert das Spiel.',
  'how.keys': 'Alle Tasten stehen in der README auf GitHub.',
  'needs.heading': 'Was du brauchst',
  'needs.browser': 'Einen aktuellen Browser mit WebGL2, zum Beispiel Chrome, Edge, Firefox oder Safari.',
  'needs.keyboard': 'Eine Tastatur: Bagger wird vorerst am Computer oder Laptop gespielt.',
  'needs.planned': 'Gamepad und Touch-Steuerung für Tablets und Handys sind geplant.',
  'needs.privacy': 'Keine Cookies, kein Tracking, keine Werbung. Das Spiel speichert deine Einstellungen nur in deinem Browser.',
  'footer.source': 'Bagger ist Open Source.',
  'footer.github': 'Bagger auf GitHub',
  'footer.releases': 'Alle Versionen',
};

const texts: Record<Lang, Texts> = { en, de };

export type TextKey = keyof Texts;

/** Returns a lookup for `lang` that fills `{name}` placeholders from `values`. */
export function useTranslations(lang: Lang) {
  return (key: TextKey, values: Record<string, string> = {}): string =>
    texts[lang][key].replace(/\{(\w+)\}/g, (match, name: string) => values[name] ?? match);
}

/** The language of an Astro locale, falling back to the default language. */
export function toLang(locale: string | undefined): Lang {
  return locale !== undefined && locale in languages ? (locale as Lang) : defaultLang;
}
