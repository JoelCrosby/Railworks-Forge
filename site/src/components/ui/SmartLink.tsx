import { A } from '@solidjs/router';
import { type JSX, Show } from 'solid-js';
import { isExternalHref } from '~/lib/links';

export interface SmartLinkProps {
  href: string;
  class?: string;
  children: JSX.Element;
}

export function SmartLink(props: SmartLinkProps) {
  return (
    <Show
      when={isExternalHref(props.href)}
      fallback={
        <A class={props.class} href={props.href} end={props.href === '/'}>
          {props.children}
        </A>
      }
    >
      <a class={props.class} href={props.href} rel="noopener noreferrer">
        {props.children}
      </a>
    </Show>
  );
}
