import { Show } from 'solid-js';
import type { SectionCopy } from '~/lib/content';

export function SectionHeader(props: SectionCopy) {
  return (
    <header class="mb-6 flex flex-col gap-1.5">
      <h2 class="text-title font-bold">{props.title}</h2>
      <Show when={props.lead}>
        <p class="max-w-[60ch] text-text-muted">{props.lead}</p>
      </Show>
    </header>
  );
}
