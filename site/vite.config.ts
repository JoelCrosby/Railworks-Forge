import mdx from '@mdx-js/rollup';
import rehypeShiki from '@shikijs/rehype';
import { solidStart } from '@solidjs/start/config';
import tailwindcss from '@tailwindcss/vite';
import { nitro } from 'nitro/vite';
import { defineConfig } from 'vite';
import rehypeSlug from 'rehype-slug';
import remarkGfm from 'remark-gfm';
import { releasesPlugin } from './build/releases-plugin.ts';
import { remarkHeadings } from './build/remark-headings.ts';

export default defineConfig({
  plugins: [
    releasesPlugin({
      repository: process.env.GITHUB_REPOSITORY ?? 'JoelCrosby/Railworks-Forge',
      token: process.env.GITHUB_TOKEN,
      fixturePath: process.env.RELEASES_FIXTURE,
    }),
    {
      ...mdx({
        jsx: true,
        jsxImportSource: 'solid-js',
        providerImportSource: 'solid-mdx',
        stylePropertyNameCase: 'css',
        elementAttributeNameCase: 'html',
        remarkPlugins: [remarkGfm, remarkHeadings],
        rehypePlugins: [
          rehypeSlug,
          [
            rehypeShiki,
            {
              themes: { light: 'github-light-default', dark: 'github-dark-default' },
              defaultColor: false,
            },
          ],
        ],
      }),
      enforce: 'pre',
    },
    solidStart({ extensions: ['mdx'] }),
    tailwindcss(),
    nitro({
      preset: 'static',
      prerender: {
        routes: ['/', '/404'],
        crawlLinks: true,
        // Cloudflare serves /download from download.html and needs a top-level 404.html.
        autoSubfolderIndex: false,
        failOnError: true,
      },
    }),
  ],
});
