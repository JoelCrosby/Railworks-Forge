import { readdir } from 'node:fs/promises';
import { join, relative, sep } from 'node:path';

const excludedPages = new Set(['404.html']);

export async function listHtmlFiles(directory: string): Promise<string[]> {
  const entries = await readdir(directory, { recursive: true, withFileTypes: true }).catch(() => {
    throw new Error(`No built site in ${directory}. Run vite build first.`);
  });

  return entries
    .filter((entry) => entry.isFile() && entry.name.endsWith('.html'))
    .map((entry) => relative(directory, join(entry.parentPath, entry.name)).split(sep).join('/'))
    .sort();
}

// Pages that belong in the search index and the sitemap.
export async function listPublicPages(directory: string): Promise<string[]> {
  const files = await listHtmlFiles(directory);

  return files.filter((file) => !excludedPages.has(file));
}

export function pageUrl(file: string): string {
  const path = file.replace(/\.html$/, '');

  return path === 'index' ? '/' : `/${path}`;
}

export function buildSitemap(files: string[], siteUrl: string): string {
  const urls = files.map((file) => `  <url><loc>${escapeXml(siteUrl + pageUrl(file))}</loc></url>`);

  return [
    '<?xml version="1.0" encoding="UTF-8"?>',
    '<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">',
    ...urls,
    '</urlset>',
    '',
  ].join('\n');
}

function escapeXml(value: string): string {
  return value
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;')
    .replaceAll("'", '&apos;');
}
