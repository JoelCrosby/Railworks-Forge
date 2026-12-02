import { For } from 'solid-js';

export interface InlineListProps {
  label: string;
  items: string[];
}

export function InlineList(props: InlineListProps) {
  return (
    <ul
      class="mt-5 flex flex-wrap gap-x-6 gap-y-2 text-[13px] text-text-muted"
      role="list"
      aria-label={props.label}
    >
      <For each={props.items}>{(item) => <InlineListItem item={item} />}</For>
    </ul>
  );
}

function InlineListItem(props: { item: string }) {
  return (
    <li>
      <span class="mr-2 font-mono text-accent-soft" aria-hidden="true" data-pagefind-ignore>
        +
      </span>
      {props.item}
    </li>
  );
}
