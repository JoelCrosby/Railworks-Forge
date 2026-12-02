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
      class="flex items-center gap-2.5 rounded-control border border-line-strong bg-panel px-2.5 py-1.5 text-[13px] text-text-faint transition-colors hover:text-text-muted sm:pr-2"
      type="button"
      aria-label={props.label}
      aria-keyshortcuts={props.keyShortcuts}
      onClick={() => props.onOpen()}
    >
      <SearchIcon class="size-3.5" />
      <span class="hidden sm:inline">{props.label}</span>
      <kbd class="hidden rounded-tag border border-line-strong px-1.5 font-mono text-[11px] sm:inline">
        {props.shortcut}
      </kbd>
    </button>
  );
}
