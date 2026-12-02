import { createSignal, onCleanup } from 'solid-js';
import { CheckIcon, CopyIcon } from '~/components/icons';

export interface CopyButtonProps {
  value: string;
  label: string;
  selectOnFailure?: () => HTMLElement | undefined;
}

type CopyState = 'idle' | 'copied' | 'selected' | 'failed';

const buttonText: Record<CopyState, string> = {
  idle: 'Copy',
  copied: 'Copied',
  selected: 'Selected',
  failed: 'Copy failed',
};

const announcements: Record<CopyState, string> = {
  idle: '',
  copied: 'Copied to the clipboard.',
  selected: 'Copying is not available. The text is selected so it can be copied manually.',
  failed: 'Copying is not available.',
};

export function CopyButton(props: CopyButtonProps) {
  const [state, setState] = createSignal<CopyState>('idle');
  let resetTimer: ReturnType<typeof setTimeout> | undefined;

  onCleanup(() => clearTimeout(resetTimer));

  async function copy() {
    clearTimeout(resetTimer);

    try {
      await navigator.clipboard.writeText(props.value);
      setState('copied');
    } catch {
      const selected = selectContents(props.selectOnFailure?.());

      setState(selected ? 'selected' : 'failed');
    }

    resetTimer = setTimeout(() => setState('idle'), 2000);
  }

  return (
    <>
      <button
        class="inline-flex min-h-6 flex-none items-center gap-1.5 rounded-control border border-line-strong px-2 py-0.5 text-[11px] text-text-muted transition-colors hover:text-text [&_svg]:size-3"
        type="button"
        aria-label={props.label}
        onClick={copy}
      >
        {state() === 'copied' ? <CheckIcon /> : <CopyIcon />}
        {buttonText[state()]}
      </button>
      <span class="sr-only" role="status">
        {announcements[state()]}
      </span>
    </>
  );
}

function selectContents(element: HTMLElement | undefined): boolean {
  const selection = window.getSelection();

  if (!element || !selection) {
    return false;
  }

  const range = document.createRange();

  range.selectNodeContents(element);
  selection.removeAllRanges();
  selection.addRange(range);

  return true;
}
