import type { JSX } from 'solid-js';

export type BadgeTone = 'accent' | 'success';

export interface BadgeProps {
  tone?: BadgeTone;
  children: JSX.Element;
}

const tones: Record<BadgeTone, string> = {
  accent: 'bg-accent-ground text-accent-soft',
  success: 'bg-success-ground text-success',
};

export function Badge(props: BadgeProps) {
  return (
    <span
      class={`inline-block rounded-tag px-2 py-0.5 text-xs font-medium ${tones[props.tone ?? 'accent']}`}
    >
      {props.children}
    </span>
  );
}
