import { createUniqueId, For } from 'solid-js';
import { SmartLink } from '~/components/ui';
import { type DocGroup, type DocPage, docHref } from '~/lib/docs';

export interface DocsNavigationProps {
  groups: DocGroup[];
  current?: DocPage;
}

export function DocsNavigation(props: DocsNavigationProps) {
  return (
    <nav class="grid gap-6 text-[13px]" aria-label="Documentation">
      <For each={props.groups}>
        {(group) => <NavigationGroup group={group} current={props.current} />}
      </For>
    </nav>
  );
}

function NavigationGroup(props: { group: DocGroup; current?: DocPage }) {
  const labelId = createUniqueId();

  return (
    <div>
      <p class="mb-1.5 px-2.5 text-xs font-medium text-text" id={labelId}>
        {props.group.title}
      </p>
      <ul class="grid gap-0.5" role="list" aria-labelledby={labelId}>
        <For each={props.group.pages}>
          {(page) => <NavigationLink page={page} active={page === props.current} />}
        </For>
      </ul>
    </div>
  );
}

function NavigationLink(props: { page: DocPage; active: boolean }) {
  return (
    <li>
      <SmartLink
        class={`block rounded-control px-2.5 py-1.5 transition-colors ${props.active ? 'bg-selected font-medium text-text' : 'text-text-muted hover:text-text'}`}
        href={docHref(props.page)}
      >
        {props.page.title}
      </SmartLink>
    </li>
  );
}
