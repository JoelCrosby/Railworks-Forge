import type { Component } from 'solid-js';
import { MDXProvider } from 'solid-mdx';
import { mdxComponents } from './mdxComponents';

export interface DocsContentProps {
  content: Component;
}

export function DocsContent(props: DocsContentProps) {
  return (
    <article class="max-w-[68ch] text-[14.5px] leading-relaxed text-text-muted">
      <MDXProvider components={mdxComponents}>
        <props.content />
      </MDXProvider>
    </article>
  );
}
