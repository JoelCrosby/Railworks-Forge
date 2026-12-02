import { Show } from 'solid-js';
import { BookOpenIcon, ChevronRightIcon } from '~/components/icons';
import { IconTile } from '~/components/ui';

export interface DocsHeaderProps {
  section?: string;
  title: string;
  description: string;
}

export function DocsHeader(props: DocsHeaderProps) {
  return (
    <header class="mb-8">
      <nav aria-label="Breadcrumb" data-pagefind-ignore>
        <ol
          class="flex flex-wrap items-center gap-1.5 text-[13px] text-text-muted [&>li]:inline-flex [&>li]:items-center [&>li]:gap-1.5 [&>li>svg]:size-3 [&>li>svg]:text-text-faint"
          role="list"
        >
          <li>
            <a class="inline-flex items-center gap-1.5 hover:text-text" href="/docs">
              <IconTile tone="settings" size="sm">
                <BookOpenIcon />
              </IconTile>
              Docs
            </a>
          </li>
          <Show when={props.section}>
            <li>
              <ChevronRightIcon />
              {props.section}
            </li>
          </Show>
          <li class="text-text" aria-current="page">
            <ChevronRightIcon />
            {props.title}
          </li>
        </ol>
      </nav>
      <h1 class="mt-4 mb-1 text-title font-bold">{props.title}</h1>
      <p class="text-text-muted">{props.description}</p>
    </header>
  );
}
