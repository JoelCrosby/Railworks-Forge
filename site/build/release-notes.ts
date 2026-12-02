import type { Element, ElementContent, Root, Text } from 'hast';
import rehypeRaw from 'rehype-raw';
import rehypeSanitize, { defaultSchema } from 'rehype-sanitize';
import rehypeStringify from 'rehype-stringify';
import remarkGfm from 'remark-gfm';
import remarkParse from 'remark-parse';
import remarkRehype from 'remark-rehype';
import { unified } from 'unified';
import { SKIP, visit } from 'unist-util-visit';

export interface ReleaseNotesOptions {
  // Prefixed to every id in the notes, so footnotes stay unique when several releases share a page.
  idPrefix: string;
  repositoryUrl: string;
}

const headingPattern = /^h([1-6])$/;
const mentionPattern = /(^|[^\w/@])@([a-z\d](?:[a-z\d-]{0,38})(?:\[bot\])?)/gi;

export async function renderReleaseNotes(
  markdown: string,
  options: ReleaseNotesOptions,
): Promise<string> {
  const file = await unified()
    .use(remarkParse)
    .use(remarkGfm)
    .use(remarkRehype, { allowDangerousHtml: true, clobberPrefix: '' })
    .use(rehypeRaw)
    .use(rehypeSanitize, { ...defaultSchema, clobberPrefix: options.idPrefix })
    .use(rehypePrefixHashLinks, options.idPrefix)
    .use(rehypeShortenRepositoryLinks, options.repositoryUrl)
    .use(rehypeLinkMentions)
    .use(rehypeNestHeadings)
    .use(rehypeStringify)
    .process(markdown);

  return String(file);
}

// Sanitising prefixes ids but not the links that point at them.
function rehypePrefixHashLinks(prefix: string) {
  return (tree: Root) => {
    visit(tree, 'element', (node: Element) => {
      const href = node.properties.href;
      const isHashLink = node.tagName === 'a' && typeof href === 'string' && href.startsWith('#');

      if (isHashLink) {
        node.properties.href = `#${prefix}${href.slice(1)}`;
      }
    });
  };
}

function rehypeShortenRepositoryLinks(repositoryUrl: string) {
  // GitHub treats owner and repository names case-insensitively, and older links may use a previous casing.
  const issuePattern = new RegExp(`^${escapeRegExp(repositoryUrl)}/(?:pull|issues)/(\\d+)$`, 'i');
  const comparePattern = new RegExp(`^${escapeRegExp(repositoryUrl)}/compare/(.+)$`, 'i');

  return (tree: Root) => {
    visit(tree, 'element', (node: Element) => {
      const href = node.properties.href;
      const [child] = node.children;
      const isBareLink =
        node.tagName === 'a' &&
        typeof href === 'string' &&
        node.children.length === 1 &&
        child.type === 'text' &&
        child.value === href;

      if (!isBareLink) {
        return;
      }

      const issue = issuePattern.exec(href)?.[1];
      const comparison = comparePattern.exec(href)?.[1];
      const shortText = issue ? `#${issue}` : comparison;

      if (shortText) {
        (child as Text).value = shortText;
      }
    });
  };
}

function rehypeLinkMentions() {
  return (tree: Root) => {
    visit(tree, 'element', (node: Element) => {
      const isExcluded = node.tagName === 'a' || node.tagName === 'code' || node.tagName === 'pre';

      if (isExcluded) {
        return SKIP;
      }

      node.children = node.children.flatMap(linkMentionsInChild);

      return undefined;
    });
  };
}

function linkMentionsInChild(child: ElementContent): ElementContent[] {
  if (child.type !== 'text') {
    return [child];
  }

  const parts: ElementContent[] = [];
  let lastIndex = 0;

  for (const match of child.value.matchAll(mentionPattern)) {
    const [, before, user] = match;
    const start = match.index + before.length;
    const account = user.replace('[bot]', '');
    const profile = user.endsWith('[bot]')
      ? `https://github.com/apps/${account}`
      : `https://github.com/${account}`;

    parts.push({ type: 'text', value: child.value.slice(lastIndex, start) });
    parts.push({
      type: 'element',
      tagName: 'a',
      properties: { href: profile },
      children: [{ type: 'text', value: `@${user}` }],
    });
    lastIndex = start + user.length + 1;
  }

  if (!parts.length) {
    return [child];
  }

  parts.push({ type: 'text', value: child.value.slice(lastIndex) });

  return parts.filter((part) => part.type !== 'text' || part.value);
}

// Each release title is an h2 on the changelog, so the highest heading in the notes becomes h3.
function rehypeNestHeadings() {
  return (tree: Root) => {
    const headings: { node: Element; level: number }[] = [];

    visit(tree, 'element', (node: Element) => {
      const level = headingPattern.exec(node.tagName)?.[1];

      if (level) {
        headings.push({ node, level: Number(level) });
      }
    });

    if (!headings.length) {
      return;
    }

    const offset = 3 - Math.min(...headings.map((heading) => heading.level));

    for (const { node, level } of headings) {
      node.tagName = `h${Math.min(level + offset, 6)}`;
    }
  };
}

function escapeRegExp(value: string): string {
  return value.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
}
