import type { JSX } from 'solid-js';

export interface GridProps {
  columns: 2 | 3;
  children: JSX.Element;
}

const columnClasses = {
  2: 'md:grid-cols-2',
  3: 'md:grid-cols-3',
};

export function Grid(props: GridProps) {
  return (
    <div class={`grid grid-cols-1 gap-3 md:gap-8 ${columnClasses[props.columns]}`}>
      {props.children}
    </div>
  );
}
