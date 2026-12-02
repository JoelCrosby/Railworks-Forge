import type { JSX } from 'solid-js';

export interface DocsMobileNavigationProps {
  label: string;
  children: JSX.Element;
}

export function DocsMobileNavigation(props: DocsMobileNavigationProps) {
  return (
    <details class="group rounded-card border border-line bg-panel">
      <summary class="flex cursor-pointer list-none items-center justify-between px-3.5 py-2.5 text-[13px] text-text-muted [&::-webkit-details-marker]:hidden">
        {props.label}
        <span class="text-text-faint group-open:rotate-90" aria-hidden="true">
          ›
        </span>
      </summary>
      <div class="border-t border-line px-1.5 py-4">{props.children}</div>
    </details>
  );
}
