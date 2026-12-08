// @ts-check
import { defineConfig } from 'astro/config';

// The site is a GitHub Pages project site: https://rgueldenpfennig.github.io/bagger/.
// English lives at /bagger/, German at /bagger/de/. The game is served unmodified from public/play/.
export default defineConfig({
  site: 'https://rgueldenpfennig.github.io',
  base: '/bagger',
  output: 'static',
  trailingSlash: 'always',
  i18n: {
    locales: ['en', 'de'],
    defaultLocale: 'en',
    routing: { prefixDefaultLocale: false },
  },
  // Everything is self-hosted and inlined where small: no requests to other origins.
  build: { inlineStylesheets: 'always' },
  devToolbar: { enabled: false },
});
