import { SearchIcon } from '~/components/icons';

export interface SearchButtonProps {
  label: string;
  shortcut: string;
  keyShortcuts: string;
  onOpen: () => void;
}

export function SearchButton(props: SearchButtonProps) {
  return (
    <button
      class="flex h-8 items-center gap-2 rounded-control border border-input-border bg-input px-2.5 text-[13px] text-text-muted transition-colors hover:text-text sm:w-56 sm:pr-1.5"
      type="button"
      aria-label={props.label}
      aria-keyshortcuts={props.keyShortcuts}
      onClick={() => props.onOpen()}
    >
      <SearchIcon class="size-3.5" />
      <span class="hidden flex-1 text-left sm:inline">{props.label}</span>
      <kbd class="hidden rounded-tag border border-input-border px-1.5 font-sans text-[11px] sm:inline">
        {props.shortcut}
      </kbd>
    </button>
  );
}
