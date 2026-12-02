import type { JSX } from 'solid-js';

export interface SplitLayoutProps {
  aside: JSX.Element;
  children: JSX.Element;
}

export function SplitLayout(props: SplitLayoutProps) {
  return (
    <div class="grid grid-cols-1 gap-6 md:grid-cols-[minmax(0,1fr)_minmax(0,1.6fr)] md:gap-10">
      <div>{props.aside}</div>
      <div class="min-w-0">{props.children}</div>
    </div>
  );
}
