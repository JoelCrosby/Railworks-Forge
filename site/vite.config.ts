import { solidStart } from '@solidjs/start/config';
import tailwindcss from '@tailwindcss/vite';
import { nitro } from 'nitro/vite';
import { defineConfig } from 'vite';
import { releasesPlugin } from './build/releases-plugin.ts';

export default defineConfig({
  plugins: [
    releasesPlugin({
      repository: process.env.GITHUB_REPOSITORY ?? 'JoelCrosby/railworks-forge',
      token: process.env.GITHUB_TOKEN,
      fixturePath: process.env.RELEASES_FIXTURE,
    }),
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
        ignore: ['/docs', '/changelog'],
      },
    }),
  ],
});
