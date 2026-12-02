import type { JSX } from 'solid-js';

export interface StackProps {
  gap?: 'sm' | 'md';
  children: JSX.Element;
}

const gaps = {
  sm: 'gap-2.5',
  md: 'gap-4',
};

export function Stack(props: StackProps) {
  return <div class={`flex min-w-0 flex-col ${gaps[props.gap ?? 'md']}`}>{props.children}</div>;
}
