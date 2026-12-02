import type { JSX } from 'solid-js';

export type CardTone = 'default' | 'highlight';

export interface CardProps {
  tone?: CardTone;
  children: JSX.Element;
}

const tones: Record<CardTone, string> = {
  default: 'border-line bg-panel',
  highlight: 'border-accent/50 bg-panel',
};

export function Card(props: CardProps) {
  return (
    <div class={`min-w-0 rounded-card border p-4 sm:p-5 ${tones[props.tone ?? 'default']}`}>
      {props.children}
    </div>
  );
}
