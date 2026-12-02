import { createEffect, createSignal, createUniqueId, For, on, Show } from 'solid-js';
import { SearchIcon } from '~/components/icons';
import type { SearchFunction, SearchLink, SearchResult } from '~/lib/search';
import type { SearchLabels } from '~/lib/site';

export interface SearchDialogProps {
  open: boolean;
  labels: SearchLabels;
  search: SearchFunction;
  onNavigate: (url: string) => void;
  onClose: () => void;
}

type SearchState = 'idle' | 'loading' | 'results' | 'empty' | 'unavailable';

interface SearchOption extends SearchLink {
  id: string;
  label: string;
  section: boolean;
}

export function SearchDialog(props: SearchDialogProps) {
  const idPrefix = createUniqueId();
  const listId = `${idPrefix}-results`;
  const [query, setQuery] = createSignal('');
  const [state, setState] = createSignal<SearchState>('idle');
  const [options, setOptions] = createSignal<SearchOption[]>([]);
  const [active, setActive] = createSignal(0);
  let dialog: HTMLDialogElement | undefined;
  let input: HTMLInputElement | undefined;
  let scroller: HTMLDivElement | undefined;
  let pressedOnBackdrop = false;

  const activeOption = () => options()[active()];
  const hasOptions = () => options().length > 0;

  createEffect(on(() => props.open, syncDialog));
  createEffect(on(query, runSearch, { defer: true }));
  createEffect(on(activeOption, scrollToOption, { defer: true }));

  function syncDialog(open: boolean) {
    const isShown = dialog?.open ?? false;

    if (open && !isShown) {
      setActive(0);
      dialog?.showModal();
      scroller?.scrollTo({ top: 0 });
      input?.select();
    }

    if (!open && isShown) {
      dialog?.close();
    }
  }

  function scrollToOption(option: SearchOption | undefined) {
    const element = option ? document.getElementById(option.id) : null;

    element?.scrollIntoView({ block: 'nearest' });
  }

  async function runSearch(text: string) {
    const trimmed = text.trim();
    const isCurrent = () => query().trim() === trimmed;

    if (!trimmed) {
      setState('idle');
      setOptions([]);

      return;
    }

    setState('loading');

    try {
      const results = await props.search(trimmed);

      if (results === undefined || !isCurrent()) {
        return;
      }

      setOptions(results.flatMap((result, index) => toOptions(result, `${idPrefix}-${index}`)));
      setActive(0);
      setState(results.length ? 'results' : 'empty');
    } catch {
      if (isCurrent()) {
        setOptions([]);
        setState('unavailable');
      }
    }
  }

  function openOption(option: SearchOption | undefined) {
    if (!option) {
      return;
    }

    props.onClose();
    props.onNavigate(option.url);
  }

  function onKeyDown(event: KeyboardEvent) {
    const count = options().length;
    const isComposing = event.isComposing || event.keyCode === 229;

    if (isComposing) {
      return;
    }

    if (event.key === 'ArrowDown' && count) {
      event.preventDefault();
      setActive((active() + 1) % count);
    }

    if (event.key === 'ArrowUp' && count) {
      event.preventDefault();
      setActive((active() - 1 + count) % count);
    }

    if (event.key === 'Enter') {
      event.preventDefault();

      if (state() === 'results') {
        openOption(activeOption());
      }
    }
  }

  return (
    <dialog
      ref={dialog}
      class="mx-auto mt-[12vh] w-[calc(100%-2rem)] max-w-160 rounded-card border border-line-strong bg-panel p-0 text-text shadow-2xl backdrop:bg-[rgb(0_0_0/0.5)]"
      aria-label={props.labels.dialogLabel}
      on:cancel={(event) => {
        event.preventDefault();
        props.onClose();
      }}
      on:close={() => props.onClose()}
      onMouseDown={(event) => {
        pressedOnBackdrop = event.target === dialog;
      }}
      onClick={(event) => {
        const clickedBackdrop = pressedOnBackdrop && event.target === dialog;

        if (clickedBackdrop) {
          props.onClose();
        }
      }}
    >
      <div class="flex items-center gap-3 border-b border-line px-4">
        <SearchIcon class="size-4 flex-none text-text-faint" />
        <input
          ref={input}
          class="w-full min-w-0 bg-transparent py-3.5 text-[15px] text-text outline-none placeholder:text-text-faint"
          type="text"
          enterkeyhint="search"
          autocomplete="off"
          spellcheck={false}
          placeholder={props.labels.placeholder}
          role="combobox"
          aria-label={props.labels.inputLabel}
          aria-expanded={hasOptions()}
          aria-controls={listId}
          aria-activedescendant={hasOptions() ? activeOption()?.id : undefined}
          aria-autocomplete="list"
          value={query()}
          onInput={(event) => setQuery(event.currentTarget.value)}
          onKeyDown={onKeyDown}
        />
        <kbd class="hidden rounded-tag border border-input-border px-1.5 font-sans text-[11px] text-text-faint sm:inline">
          Esc
        </kbd>
      </div>
      <div ref={scroller} class="max-h-[60vh] overflow-y-auto p-2">
        <p class="px-3 py-6 text-center text-[13.5px] text-text-muted empty:hidden" role="status">
          <Show when={!hasOptions() || state() === 'empty'}>
            {statusMessage(state(), props.labels)}
          </Show>
        </p>
        <ul class="grid gap-0.5" id={listId} role="listbox" aria-label={props.labels.results}>
          <For each={options()}>
            {(option, index) => {
              return (
                <SearchOptionItem
                  option={option}
                  active={index() === active()}
                  onHover={() => setActive(index())}
                  onSelect={() => openOption(option)}
                />
              );
            }}
          </For>
        </ul>
      </div>
    </dialog>
  );
}

function SearchOptionItem(props: {
  option: SearchOption;
  active: boolean;
  onHover: () => void;
  onSelect: () => void;
}) {
  return (
    <li
      class={`cursor-pointer rounded-card px-3 py-2.5 ${props.option.section ? 'ml-4 border-l border-line' : ''} ${props.active ? 'bg-accent-ground' : ''}`}
      id={props.option.id}
      role="option"
      aria-selected={props.active}
      aria-label={props.option.label}
      onMouseMove={(event) => {
        const moved = event.movementX !== 0 || event.movementY !== 0;

        if (moved) {
          props.onHover();
        }
      }}
      onClick={() => props.onSelect()}
    >
      <span
        class={`block text-[13.5px] font-medium ${props.active ? 'text-accent-soft' : 'text-text'}`}
      >
        {props.option.title}
      </span>
      <span
        class="mt-0.5 block text-[12.5px] text-text-muted [&_mark]:bg-transparent [&_mark]:font-medium [&_mark]:text-accent-soft"
        innerHTML={props.option.excerpt}
      />
    </li>
  );
}

function statusMessage(state: SearchState, labels: SearchLabels): string {
  const messages: Record<SearchState, string> = {
    idle: labels.idle,
    loading: labels.loading,
    results: '',
    empty: labels.empty,
    unavailable: labels.unavailable,
  };

  return messages[state];
}

function toOptions(result: SearchResult, id: string): SearchOption[] {
  const page = { ...result, id, label: result.title, section: false };
  const sections = result.sections.map((section, index) => {
    return {
      ...section,
      id: `${id}-${index}`,
      label: `${result.title}: ${section.title}`,
      section: true,
    };
  });

  return [page, ...sections];
}
