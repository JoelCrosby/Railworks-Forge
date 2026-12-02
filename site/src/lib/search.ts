export interface SearchLink {
  title: string;
  url: string;
  excerpt: string;
}

export interface SearchResult extends SearchLink {
  sections: SearchLink[];
}

export interface PagefindResultData {
  url: string;
  excerpt: string;
  meta: { title?: string };
  sub_results?: { title: string; url: string; excerpt: string }[];
}

export interface PagefindModule {
  options(options: { excerptLength?: number }): Promise<void>;
  debouncedSearch(
    query: string,
    options?: object,
    delay?: number,
  ): Promise<{ results: { data(): Promise<PagefindResultData> }[] } | null>;
}

export type SearchFunction = (query: string) => Promise<SearchResult[] | undefined>;

export interface ShortcutEvent {
  key: string;
  ctrlKey: boolean;
  metaKey: boolean;
  shiftKey: boolean;
  altKey: boolean;
}

const pagefindPath = '/pagefind/pagefind.js';
const maxResults = 8;
const maxSections = 3;

// Retries the import after a failure, so a dropped connection does not disable search until reload.
export function createLoader<T>(load: () => Promise<T>): () => Promise<T> {
  let pending: Promise<T> | undefined;

  return () => {
    pending ??= load().catch((error: unknown) => {
      pending = undefined;
      throw error;
    });

    return pending;
  };
}

export const loadPagefind = createLoader(async () => {
  const module = (await import(/* @vite-ignore */ pagefindPath)) as PagefindModule;

  await module.options({ excerptLength: 18 });

  return module;
});

// The search returns undefined when a newer search has replaced it before it finished.
export function createSiteSearch(load: () => Promise<PagefindModule>): SearchFunction {
  return async (query) => {
    const module = await load();
    const search = await module.debouncedSearch(query, {}, 150);

    if (!search) {
      return undefined;
    }

    const results = search.results.slice(0, maxResults);
    const data = await Promise.all(results.map((result) => result.data()));

    return data.map(toSearchResult);
  };
}

export const searchSite = createSiteSearch(loadPagefind);

export function toSearchResult(data: PagefindResultData): SearchResult {
  const sections = (data.sub_results ?? [])
    .filter((section) => section.url.includes('#'))
    .slice(0, maxSections);

  return {
    title: data.meta.title ?? data.url,
    url: data.url,
    excerpt: data.excerpt,
    sections,
  };
}

export function isSearchShortcut(event: ShortcutEvent, applePlatform: boolean): boolean {
  const modifier = applePlatform
    ? event.metaKey && !event.ctrlKey
    : event.ctrlKey && !event.metaKey;

  return modifier && !event.shiftKey && !event.altKey && event.key.toLowerCase() === 'k';
}

export function isApplePlatform(platform: string): boolean {
  return /mac|iphone|ipad|ipod/i.test(platform);
}
