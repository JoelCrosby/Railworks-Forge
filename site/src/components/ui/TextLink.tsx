import type { JSX } from 'solid-js';
import { SmartLink } from './SmartLink';

export interface TextLinkProps {
  href: string;
  children: JSX.Element;
}

export function TextLink(props: TextLinkProps) {
  return (
    <SmartLink
      class="text-accent-soft underline decoration-accent-soft/40 underline-offset-2 hover:decoration-accent-soft"
      href={props.href}
    >
      {props.children}
    </SmartLink>
  );
}
