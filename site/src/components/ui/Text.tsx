import type { JSX } from 'solid-js';

export type TextTone = 'default' | 'muted' | 'faint';

export interface TextProps {
  tone?: TextTone;
  children: JSX.Element;
}

const tones: Record<TextTone, string> = {
  default: 'text-text',
  muted: 'text-text-muted',
  faint: 'text-text-faint',
};

export function Text(props: TextProps) {
  return (
    <p class={`max-w-[64ch] text-[13.5px] ${tones[props.tone ?? 'muted']}`}>{props.children}</p>
  );
}
