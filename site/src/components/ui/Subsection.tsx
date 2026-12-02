import type { JSX } from 'solid-js';
import { Heading } from './Heading';

export interface SubsectionProps {
  title: string;
  children: JSX.Element;
}

export function Subsection(props: SubsectionProps) {
  return (
    <section class="flex min-w-0 flex-col gap-4">
      <Heading level={2}>{props.title}</Heading>
      {props.children}
    </section>
  );
}
