import GithubSlugger from 'github-slugger';
import type { Root } from 'mdast';
import { toString } from 'mdast-util-to-string';
import { valueToEstree } from 'estree-util-value-to-estree';
import { visit } from 'unist-util-visit';
import type { DocHeading } from '../src/lib/docs.ts';

// Ids use the same slugger as rehype-slug, so they match the rendered heading ids.
export function remarkHeadings() {
  return (tree: Root) => {
    const slugger = new GithubSlugger();
    const headings: DocHeading[] = [];

    visit(tree, 'heading', (node) => {
      const text = toString(node);
      const id = slugger.slug(text);

      if (node.depth === 2) {
        headings.push({ id, text });
      }
    });

    tree.children.push({
      type: 'mdxjsEsm',
      value: '',
      data: {
        estree: {
          type: 'Program',
          sourceType: 'module',
          body: [
            {
              type: 'ExportNamedDeclaration',
              specifiers: [],
              attributes: [],
              declaration: {
                type: 'VariableDeclaration',
                kind: 'const',
                declarations: [
                  {
                    type: 'VariableDeclarator',
                    id: { type: 'Identifier', name: 'headings' },
                    init: valueToEstree(headings),
                  },
                ],
              },
            },
          ],
        },
      },
    } as never);
  };
}
