import { children, type JSX, Show } from 'solid-js';

export interface PageHeadingProps {
  eyebrow?: string;
  title: string;
  description?: string;
  children?: JSX.Element;
}

export function PageHeading(props: PageHeadingProps) {
  const actions = children(() => props.children);

  return (
    <header class="flex flex-col gap-4 py-14 sm:py-20">
      <Show when={props.eyebrow}>
        <span class="font-mono text-xs tracking-wide text-accent-soft" data-pagefind-ignore>
          {props.eyebrow}
        </span>
      </Show>
      <h1 class="font-display text-heading font-light">{props.title}</h1>
      <Show when={props.description}>
        <p class="max-w-[56ch] text-[15px] text-text-muted">{props.description}</p>
      </Show>
      <Show when={actions()}>
        <div class="pt-2">{actions()}</div>
      </Show>
    </header>
  );
}
