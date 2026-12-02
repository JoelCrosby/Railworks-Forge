import type { JSX } from 'solid-js';

export interface SiteShellProps {
  header: JSX.Element;
  footer: JSX.Element;
  children: JSX.Element;
}

export function SiteShell(props: SiteShellProps) {
  return (
    <div class="flex min-h-dvh flex-col">
      <a
        class="sr-only rounded-control bg-accent px-3 py-2 text-on-accent focus:not-sr-only focus:absolute focus:top-3 focus:left-3 focus:z-20"
        href="#content"
      >
        Skip to content
      </a>
      {props.header}
      <main class="flex-1" id="content" data-pagefind-body>
        {props.children}
      </main>
      {props.footer}
    </div>
  );
}
