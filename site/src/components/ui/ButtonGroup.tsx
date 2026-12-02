import type { JSX } from 'solid-js';

export interface ButtonGroupProps {
  children: JSX.Element;
}

export function ButtonGroup(props: ButtonGroupProps) {
  return <div class="flex flex-wrap items-center gap-2.5">{props.children}</div>;
}
