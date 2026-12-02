import { For } from 'solid-js';

export interface ChecksumEntry {
  label: string;
  hash: string;
}

export interface ChecksumListProps {
  entries: ChecksumEntry[];
}

export function ChecksumList(props: ChecksumListProps) {
  return (
    <dl class="grid gap-2 font-mono text-[11px] text-text-muted">
      <For each={props.entries}>{(entry) => <ChecksumItem entry={entry} />}</For>
    </dl>
  );
}

function ChecksumItem(props: { entry: ChecksumEntry }) {
  return (
    <div class="rounded-control border border-line bg-sunken px-2.5 py-2">
      <dt class="mb-0.5 font-medium text-text">{props.entry.label}</dt>
      <dd class="break-all">{props.entry.hash}</dd>
    </div>
  );
}
