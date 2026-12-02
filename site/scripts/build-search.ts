import { readFile, rm } from 'node:fs/promises';
import { join } from 'node:path';
import * as pagefind from 'pagefind';
import { listPublicPages, pageUrl } from '../build/site-pages.ts';

const siteDirectory = join(import.meta.dirname, '..', '.output', 'public');
const outputDirectory = join(siteDirectory, 'pagefind');
// The site uses its own search dialog, so Pagefind's prebuilt interfaces are not deployed.
const unusedFiles = [
  'pagefind-ui.js',
  'pagefind-ui.css',
  'pagefind-modular-ui.js',
  'pagefind-modular-ui.css',
  'pagefind-component-ui.js',
  'pagefind-component-ui.css',
  'pagefind-highlight.js',
];

try {
  const pages = await indexSite();

  await Promise.all(unusedFiles.map((file) => rm(join(outputDirectory, file), { force: true })));
  console.log(`Indexed ${pages} pages for search`);
} finally {
  await pagefind.close();
}

async function indexSite(): Promise<number> {
  const { index, errors } = await pagefind.createIndex({ forceLanguage: 'en' });

  if (!index) {
    throw new Error(`Could not create the search index: ${errors.join(', ')}`);
  }

  const pages = await listPublicPages(siteDirectory);

  for (const file of pages) {
    const content = await readFile(join(siteDirectory, file), 'utf8');
    const response = await index.addHTMLFile({ url: pageUrl(file), content });

    if (response.errors.length) {
      throw new Error(`Could not index ${file}: ${response.errors.join(', ')}`);
    }
  }

  const written = await index.writeFiles({ outputPath: outputDirectory });

  if (written.errors.length) {
    throw new Error(`Could not write the search index: ${written.errors.join(', ')}`);
  }

  return pages.length;
}
