import { solidStart } from '@solidjs/start/config';
import tailwindcss from '@tailwindcss/vite';
import { nitro } from 'nitro/vite';
import { defineConfig } from 'vite';

export default defineConfig({
  plugins: [
    solidStart(),
    tailwindcss(),
    nitro({
      preset: 'static',
      prerender: {
        routes: ['/', '/404'],
        crawlLinks: true,
        // Cloudflare serves /download from download.html and needs a top-level 404.html.
        autoSubfolderIndex: false,
        failOnError: true,
        // Linked from the header and footer before their pages exist. Remove each entry when its route is added.
        ignore: ['/download', '/docs', '/changelog'],
      },
    }),
  ],
});
