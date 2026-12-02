import { Show } from 'solid-js';
import { SmartLink } from '~/components/ui';
import { type DocNeighbours, type DocPage, docHref } from '~/lib/docs';

export interface DocsPagerProps {
  neighbours: DocNeighbours;
}

export function DocsPager(props: DocsPagerProps) {
  return (
    <nav
      class="mt-12 grid grid-cols-2 gap-3"
      aria-label="Previous and next pages"
      data-pagefind-ignore="all"
    >
      <div>
        <Show when={props.neighbours.previous} keyed>
          {(page) => <PagerLink page={page} label="Previous" align="start" />}
        </Show>
      </div>
      <div>
        <Show when={props.neighbours.next} keyed>
          {(page) => <PagerLink page={page} label="Next" align="end" />}
        </Show>
      </div>
    </nav>
  );
}

function PagerLink(props: { page: DocPage; label: string; align: 'start' | 'end' }) {
  return (
    <SmartLink
      class={`block rounded-card border border-line bg-panel px-3.5 py-3 text-[13px] transition-colors hover:border-line-strong ${props.align === 'end' ? 'text-right' : ''}`}
      href={docHref(props.page)}
    >
      <span class="block text-[11.5px] text-text-faint">{props.label}</span>
      {props.page.title}
    </SmartLink>
  );
}
