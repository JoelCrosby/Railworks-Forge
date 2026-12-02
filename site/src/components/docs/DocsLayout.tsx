import type { JSX } from 'solid-js';

export interface DocsLayoutProps {
  navigation: JSX.Element;
  mobileNavigation: JSX.Element;
  contents: JSX.Element;
  children: JSX.Element;
}

export function DocsLayout(props: DocsLayoutProps) {
  return (
    <div class="mx-auto grid w-full max-w-7xl grid-cols-1 lg:grid-cols-[240px_minmax(0,1fr)] xl:grid-cols-[240px_minmax(0,1fr)_200px]">
      <aside class="hidden border-r border-line px-4 py-8 lg:block" data-pagefind-ignore="all">
        <div class="sticky top-6">{props.navigation}</div>
      </aside>
      <div class="min-w-0 px-4 py-8 sm:px-10 lg:py-10">
        <div class="mb-6 lg:hidden" data-pagefind-ignore="all">
          {props.mobileNavigation}
        </div>
        {props.children}
      </div>
      <aside class="hidden border-l border-line px-4 py-10 xl:block" data-pagefind-ignore="all">
        <div class="sticky top-6">{props.contents}</div>
      </aside>
    </div>
  );
}
