import { children, type JSX, Show } from 'solid-js';

export interface PageHeadingProps {
  eyebrow?: string;
  title: string;
  badges?: JSX.Element;
  description?: string;
  children?: JSX.Element;
}

export function PageHeading(props: PageHeadingProps) {
  const actions = children(() => props.children);
  const badges = children(() => props.badges);

  return (
    <header class="flex flex-col gap-2 pt-10 pb-6">
      <Show when={props.eyebrow}>
        <span class="text-xs font-semibold text-text-muted" data-pagefind-ignore>
          {props.eyebrow}
        </span>
      </Show>
      <div class="flex flex-wrap items-center gap-2.5">
        <h1 class="text-title font-bold">{props.title}</h1>
        <Show when={badges()}>
          <div class="flex flex-wrap gap-1.5" data-pagefind-ignore>
            {badges()}
          </div>
        </Show>
      </div>
      <Show when={props.description}>
        <p class="max-w-[60ch] text-text-muted">{props.description}</p>
      </Show>
      <Show when={actions()}>
        <div class="pt-3">{actions()}</div>
      </Show>
    </header>
  );
}
