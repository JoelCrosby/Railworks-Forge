import { writeFile } from 'node:fs/promises';
import { join } from 'node:path';
import { buildSitemap, listPublicPages } from '../build/site-pages.ts';
import { site } from '../src/lib/site.ts';

const siteDirectory = join(import.meta.dirname, '..', '.output', 'public');
const pages = await listPublicPages(siteDirectory);

await writeFile(join(siteDirectory, 'sitemap.xml'), buildSitemap(pages, site.url));
await writeFile(
  join(siteDirectory, 'robots.txt'),
  `User-agent: *\nAllow: /\n\nSitemap: ${site.url}/sitemap.xml\n`,
);

console.log(`Wrote sitemap.xml with ${pages.length} pages, and robots.txt`);
