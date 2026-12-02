import { mkdir, mkdtemp, rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { describe, expect, it, vi } from 'vitest';
import sharp from 'sharp';
import { buildSitemap, listHtmlFiles, listPublicPages, pageUrl } from '../build/site-pages';
import {
  createLoader,
  createSiteSearch,
  isApplePlatform,
  isSearchShortcut,
  type PagefindModule,
  type PagefindResultData,
  type ShortcutEvent,
  toSearchResult,
} from '../src/lib/search';
import { site } from '../src/lib/site';

describe('toSearchResult', () => {
  it('keeps the page and up to three sections that link to headings', () => {
    const result = toSearchResult({
      url: '/docs/wine',
      excerpt: 'Install <mark>Wine</mark>',
      meta: { title: 'Wine and serz64.exe' },
      sub_results: [
        { title: 'Wine and serz64.exe', url: '/docs/wine', excerpt: 'Page' },
        { title: 'Why Wine is needed', url: '/docs/wine#why-wine-is-needed', excerpt: 'a' },
        { title: 'Install Wine', url: '/docs/wine#install-wine', excerpt: 'b' },
        { title: 'How serz64.exe is run', url: '/docs/wine#how-serz64exe-is-run', excerpt: 'c' },
        { title: 'If saving fails', url: '/docs/wine#if-saving-fails', excerpt: 'd' },
      ],
    });

    expect(result.title).toBe('Wine and serz64.exe');
    expect(result.excerpt).toBe('Install <mark>Wine</mark>');
    expect(result.sections.map((section) => section.url)).toEqual([
      '/docs/wine#why-wine-is-needed',
      '/docs/wine#install-wine',
      '/docs/wine#how-serz64exe-is-run',
    ]);
  });

  it('falls back to the URL when the page has no title', () => {
    const result = toSearchResult({ url: '/download', excerpt: '', meta: {} });

    expect(result.title).toBe('/download');
    expect(result.sections).toEqual([]);
  });
});

function fakeModule(results: PagefindResultData[] | null): PagefindModule {
  return {
    options: async () => {},
    debouncedSearch: async () => {
      return results && { results: results.map((data) => ({ data: async () => data })) };
    },
  };
}

function page(index: number): PagefindResultData {
  return { url: `/docs/page-${index}`, excerpt: '', meta: { title: `Page ${index}` } };
}

describe('createSiteSearch', () => {
  it('returns undefined when a newer search replaced this one', async () => {
    const search = createSiteSearch(async () => fakeModule(null));

    expect(await search('wine')).toBeUndefined();
  });

  it('returns at most eight pages', async () => {
    const pages = Array.from({ length: 12 }, (_, index) => page(index));
    const search = createSiteSearch(async () => fakeModule(pages));
    const results = await search('page');

    expect(results?.map((result) => result.url)).toEqual(pages.slice(0, 8).map((p) => p.url));
  });
});

describe('createLoader', () => {
  it('loads once and reuses the result', async () => {
    const load = vi.fn(async () => 'module');
    const loader = createLoader(load);

    await loader();
    await loader();

    expect(load).toHaveBeenCalledTimes(1);
  });

  it('tries again after a failed load', async () => {
    const load = vi.fn().mockRejectedValueOnce(new Error('offline')).mockResolvedValue('module');
    const loader = createLoader(load);

    await expect(loader()).rejects.toThrow('offline');
    await expect(loader()).resolves.toBe('module');
  });
});

describe('isSearchShortcut', () => {
  const press = (overrides: Partial<ShortcutEvent>): ShortcutEvent => {
    return {
      key: 'k',
      ctrlKey: false,
      metaKey: false,
      shiftKey: false,
      altKey: false,
      ...overrides,
    };
  };

  it('uses Ctrl+K on Windows and Linux', () => {
    expect(isSearchShortcut(press({ ctrlKey: true }), false)).toBe(true);
    expect(isSearchShortcut(press({ metaKey: true }), false)).toBe(false);
  });

  it('uses Cmd+K on Apple platforms, leaving Ctrl+K to text fields', () => {
    expect(isSearchShortcut(press({ metaKey: true }), true)).toBe(true);
    expect(isSearchShortcut(press({ ctrlKey: true }), true)).toBe(false);
  });

  it('ignores the shortcut with Shift or Alt', () => {
    expect(isSearchShortcut(press({ ctrlKey: true, shiftKey: true }), false)).toBe(false);
    expect(isSearchShortcut(press({ ctrlKey: true, altKey: true }), false)).toBe(false);
  });
});

describe('isApplePlatform', () => {
  it.each([
    ['macOS', true],
    ['MacIntel', true],
    ['iPhone', true],
    ['Windows', false],
    ['Linux x86_64', false],
  ])('treats %s as Apple: %s', (platform, expected) => {
    expect(isApplePlatform(platform)).toBe(expected);
  });
});

describe('search pages', () => {
  it('turns built files into page URLs', () => {
    expect(pageUrl('index.html')).toBe('/');
    expect(pageUrl('docs.html')).toBe('/docs');
    expect(pageUrl('docs/wine.html')).toBe('/docs/wine');
  });

  it('lists HTML files with forward slashes, sorted', async () => {
    const directory = await mkdtemp(join(tmpdir(), 'search-pages-'));

    await mkdir(join(directory, 'docs'));
    await Promise.all(
      ['index.html', 'docs/wine.html', 'docs.html', 'style.css'].map((file) => {
        return writeFile(join(directory, file), '');
      }),
    );

    expect(await listHtmlFiles(directory)).toEqual(['docs.html', 'docs/wine.html', 'index.html']);
    await rm(directory, { recursive: true });
  });
});

describe('site files', () => {
  it('leaves the 404 page out of the public pages', async () => {
    const directory = await mkdtemp(join(tmpdir(), 'site-pages-'));

    await Promise.all(
      ['index.html', '404.html', 'download.html'].map((file) => {
        return writeFile(join(directory, file), '');
      }),
    );

    expect(await listPublicPages(directory)).toEqual(['download.html', 'index.html']);
    await rm(directory, { recursive: true });
  });

  it('explains a missing build', async () => {
    await expect(listHtmlFiles('/does/not/exist')).rejects.toThrow('Run vite build first');
  });

  it('writes a sitemap with escaped page URLs', () => {
    expect(buildSitemap(['index.html', 'docs/a&b.html'], 'https://example.com')).toBe(
      [
        '<?xml version="1.0" encoding="UTF-8"?>',
        '<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">',
        '  <url><loc>https://example.com/</loc></url>',
        '  <url><loc>https://example.com/docs/a&amp;b</loc></url>',
        '</urlset>',
        '',
      ].join('\n'),
    );
  });

  it('has a social image with the size the page tags declare', async () => {
    const metadata = await sharp(join(import.meta.dirname, '..', 'public', 'og.jpg')).metadata();

    expect([metadata.width, metadata.height]).toEqual([
      site.socialImage.width,
      site.socialImage.height,
    ]);
  });
});
