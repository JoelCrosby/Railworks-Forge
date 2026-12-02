import { For } from 'solid-js';
import { CheckIcon } from '~/components/icons';

export interface CheckListProps {
  items: string[];
}

export function CheckList(props: CheckListProps) {
  return (
    <ul class="grid gap-2.5 text-[13.5px] text-text-muted">
      <For each={props.items}>{(item) => <CheckListItem item={item} />}</For>
    </ul>
  );
}

function CheckListItem(props: { item: string }) {
  return (
    <li class="grid grid-cols-[18px_1fr] gap-2">
      <CheckIcon class="mt-1 size-3.5 text-accent-soft" />
      {props.item}
    </li>
  );
}
