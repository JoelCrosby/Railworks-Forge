import { For } from 'solid-js';
import type { SiteLink } from '~/lib/links';
import { SmartLink } from './SmartLink';

export interface LinkListProps {
  links: SiteLink[];
  label?: string;
  layout: 'row' | 'column';
}

const layouts = {
  row: 'flex flex-wrap gap-x-5.5 gap-y-2',
  column: 'grid gap-1.5',
};

export function LinkList(props: LinkListProps) {
  return (
    <ul class={layouts[props.layout]} aria-label={props.label}>
      <For each={props.links}>{(link) => <LinkListItem link={link} />}</For>
    </ul>
  );
}

function LinkListItem(props: { link: SiteLink }) {
  return (
    <li>
      <SmartLink class="transition-colors hover:text-text" href={props.link.href}>
        {props.link.label}
      </SmartLink>
    </li>
  );
}
