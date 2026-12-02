import { readdirSync, readFileSync } from 'node:fs';
import { valueToEstree } from 'estree-util-value-to-estree';
import GithubSlugger from 'github-slugger';
import type { Root } from 'mdast';
import { describe, expect, it } from 'vitest';
import { remarkHeadings } from '../build/remark-headings';
import { docHref, docPages, findDocGroup, findDocPage, findNeighbours } from '../src/lib/docs';

const contentFiles = readdirSync(new URL('../src/content/docs/', import.meta.url));

describe('docs pages', () => {
  it('has a content file for every page and a page for every content file', () => {
    const expected = docPages.map((page) => `${page.slug || 'index'}.mdx`).sort();

    expect(contentFiles.sort()).toEqual(expected);
  });

  it('uses each slug once', () => {
    const slugs = docPages.map((page) => page.slug);

    expect(new Set(slugs).size).toBe(slugs.length);
  });

  it('links the introduction to /docs and other pages below it', () => {
    expect(docHref(docPages[0])).toBe('/docs');
    expect(docHref(docPages[1])).toBe('/docs/install-windows');
  });

  it('finds pages, their group and their neighbours', () => {
    const page = findDocPage('first-run');

    expect(page && findDocGroup(page)?.title).toBe('Getting started');
    expect(page && findNeighbours(page)).toEqual({
      previous: findDocPage('install-linux'),
      next: findDocPage('routes'),
    });
  });

  it('has no previous page for the first page and no next page for the last', () => {
    expect(findNeighbours(docPages[0]).previous).toBeUndefined();
    expect(findNeighbours(docPages[docPages.length - 1]).next).toBeUndefined();
  });

  it('returns nothing for an unknown slug', () => {
    expect(findDocPage('does-not-exist')).toBeUndefined();
  });
});

describe('remarkHeadings', () => {
  function exportedHeadings(markdown: string[]): unknown {
    const tree: Root = {
      type: 'root',
      children: markdown.map((line) => {
        const depth = line.indexOf(' ') as 1 | 2 | 3;

        return {
          type: 'heading',
          depth,
          children: [{ type: 'text', value: line.slice(depth + 1) }],
        };
      }),
    };

    remarkHeadings()(tree);

    const esm = tree.children.at(-1) as unknown as {
      data: { estree: { body: { declaration: { declarations: { init: unknown }[] } }[] } };
    };

    return esm.data.estree.body[0].declaration.declarations[0].init;
  }

  it('exports second-level headings with ids that match rehype-slug', () => {
    const init = exportedHeadings(['## Install Wine', '### Arch Linux', '## Install Wine']);

    expect(init).toEqual(
      valueToEstree([
        { id: 'install-wine', text: 'Install Wine' },
        { id: 'install-wine-1', text: 'Install Wine' },
      ]),
    );
  });
});

describe('cross-links', () => {
  const linkPattern = /\]\(\/docs\/?([a-z-]*)#([a-z-]+)\)/g;

  it('point at headings that exist on the target page', () => {
    const broken = contentFiles.flatMap((file) => {
      const source = readFileSync(new URL(`../src/content/docs/${file}`, import.meta.url), 'utf8');

      return [...source.matchAll(linkPattern)].flatMap(([link, slug, anchor]) => {
        return headingIds(slug || 'index').includes(anchor) ? [] : [`${file}: ${link}`];
      });
    });

    expect(broken).toEqual([]);
  });
});

function headingIds(fileName: string): string[] {
  const source = readFileSync(
    new URL(`../src/content/docs/${fileName}.mdx`, import.meta.url),
    'utf8',
  );
  const slugger = new GithubSlugger();

  return source
    .split('\n')
    .filter((line) => /^#{2,6} /.test(line))
    .map((line) => slugger.slug(line.replace(/^#+ /, '')));
}
