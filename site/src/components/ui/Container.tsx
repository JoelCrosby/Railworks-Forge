import type { JSX } from 'solid-js';

export interface ContainerProps {
  children: JSX.Element;
}

export function Container(props: ContainerProps) {
  return <div class="relative mx-auto w-full max-w-6xl px-4 sm:px-10">{props.children}</div>;
}
