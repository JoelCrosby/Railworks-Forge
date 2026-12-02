import type { JSX } from 'solid-js';
import type { TileTone } from '~/lib/content';

export interface IconTileProps {
  tone: TileTone;
  size?: 'sm' | 'md';
  children: JSX.Element;
}

// The app marks each level of its navigation with one of these colours, so the site uses the same tile for the
// same kind of page.
const tones: Record<TileTone, string> = {
  route: 'bg-crumb-route',
  scenario: 'bg-crumb-scenario',
  consist: 'bg-crumb-consist',
  settings: 'bg-crumb-settings',
};

const sizes = {
  sm: 'size-[18px] rounded-tag [&_svg]:size-[11px]',
  md: 'size-[26px] rounded-control [&_svg]:size-[15px]',
};

export function IconTile(props: IconTileProps) {
  return (
    <span
      class={`grid flex-none place-items-center text-white ${tones[props.tone]} ${sizes[props.size ?? 'md']}`}
    >
      {props.children}
    </span>
  );
}
