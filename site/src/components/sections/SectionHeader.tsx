import { Show } from 'solid-js';
import type { SectionCopy } from '~/lib/content';

export interface SectionHeaderProps extends SectionCopy {
  flush?: boolean;
}

export function SectionHeader(props: SectionHeaderProps) {
  return (
    <header class={`flex flex-col gap-3 ${props.flush ? '' : 'mb-8'}`}>
      <Show when={props.label}>
        <span class="font-mono text-xs tracking-wide text-accent-soft" data-pagefind-ignore>
          {props.label}
        </span>
      </Show>
      <h2 class="max-w-[18ch] font-display text-heading font-light">{props.title}</h2>
      <Show when={props.lead}>
        <p class="max-w-[52ch] text-[15px] text-text-muted">{props.lead}</p>
      </Show>
    </header>
  );
}
