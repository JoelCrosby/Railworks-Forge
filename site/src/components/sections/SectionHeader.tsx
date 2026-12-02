import { Show } from 'solid-js';
import type { SectionCopy } from '~/lib/content';

export interface SectionHeaderProps extends SectionCopy {
  flush?: boolean;
}

export function SectionHeader(props: SectionHeaderProps) {
  return (
    <header class={`flex flex-col gap-1.5 ${props.flush ? '' : 'mb-6'}`}>
      <Show when={props.label}>
        <span class="text-xs font-semibold text-text-muted" data-pagefind-ignore>
          {props.label}
        </span>
      </Show>
      <h2 class="text-title font-bold">{props.title}</h2>
      <Show when={props.lead}>
        <p class="max-w-[60ch] text-text-muted">{props.lead}</p>
      </Show>
    </header>
  );
}
