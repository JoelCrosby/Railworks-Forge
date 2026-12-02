import type { JSX } from 'solid-js';
import { Dynamic } from 'solid-js/web';

export interface HeadingProps {
  level: 2 | 3;
  children: JSX.Element;
}

export function Heading(props: HeadingProps) {
  return (
    <Dynamic component={`h${props.level}`} class="text-[15px] font-medium text-text">
      {props.children}
    </Dynamic>
  );
}
