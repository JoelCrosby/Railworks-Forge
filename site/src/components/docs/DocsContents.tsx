import { For, Show } from 'solid-js';
import type { DocHeading } from '~/lib/docs';

export interface DocsContentsProps {
  headings: DocHeading[];
}

export function DocsContents(props: DocsContentsProps) {
  return (
    <Show when={props.headings.length}>
      <nav class="text-[12.5px]" aria-labelledby="docs-contents-title">
        <h2 class="mb-2.5 text-xs font-medium text-text" id="docs-contents-title">
          On this page
        </h2>
        <ul class="grid gap-2" role="list">
          <For each={props.headings}>{(heading) => <ContentsLink heading={heading} />}</For>
        </ul>
      </nav>
    </Show>
  );
}

function ContentsLink(props: { heading: DocHeading }) {
  return (
    <li>
      <a class="text-text-muted transition-colors hover:text-text" href={`#${props.heading.id}`}>
        {props.heading.text}
      </a>
    </li>
  );
}
