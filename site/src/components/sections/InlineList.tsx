import { For } from 'solid-js';

export interface InlineListProps {
  label: string;
  items: string[];
}

export function InlineList(props: InlineListProps) {
  return (
    <ul class="mt-4 flex flex-wrap gap-2" role="list" aria-label={props.label}>
      <For each={props.items}>{(item) => <InlineListItem item={item} />}</For>
    </ul>
  );
}

function InlineListItem(props: { item: string }) {
  return (
    <li class="inline-flex h-7 items-center rounded-full border border-line-strong px-3 text-xs">
      {props.item}
    </li>
  );
}
