import type { JSX } from 'solid-js';

export interface SectionProps {
  divided?: boolean;
  children: JSX.Element;
}

export function Section(props: SectionProps) {
  return (
    <section class={props.divided ? 'border-t border-line py-10' : 'pb-10'}>
      {props.children}
    </section>
  );
}
