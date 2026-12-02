import { Show } from 'solid-js';

export interface DocsHeaderProps {
  section?: string;
  title: string;
  description: string;
}

export function DocsHeader(props: DocsHeaderProps) {
  return (
    <header class="mb-8">
      <Show when={props.section}>
        <span class="text-[12.5px] text-accent-soft" data-pagefind-ignore>
          {props.section}
        </span>
      </Show>
      <h1 class="mt-2 mb-1.5 font-display text-4xl font-light tracking-tight">{props.title}</h1>
      <p class="text-[15px] text-text-muted">{props.description}</p>
    </header>
  );
}
