// solid-mdx ships types but its package.json "exports" does not point at them.
declare module 'solid-mdx' {
  import type { Component, JSX } from 'solid-js';

  export const MDXProvider: Component<{
    components: Record<string, Component<any>>;
    children: JSX.Element;
  }>;
}
