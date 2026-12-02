import type { JSX } from 'solid-js';

export type SectionSpacing = 'normal' | 'large';

export interface SectionProps {
  divided?: boolean;
  spacing?: SectionSpacing;
  children: JSX.Element;
}

const spacings: Record<SectionSpacing, { plain: string; divided: string }> = {
  normal: { plain: 'pb-10', divided: 'py-10' },
  large: { plain: 'pb-18', divided: 'py-18' },
};

export function Section(props: SectionProps) {
  const classes = () => {
    const spacing = spacings[props.spacing ?? 'normal'];

    return props.divided ? `border-t border-line ${spacing.divided}` : spacing.plain;
  };

  return <section class={classes()}>{props.children}</section>;
}
