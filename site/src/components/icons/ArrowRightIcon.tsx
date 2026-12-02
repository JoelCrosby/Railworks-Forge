import type { IconProps } from './IconProps';

export function ArrowRightIcon(props: IconProps) {
  return (
    <svg class={props.class} viewBox="0 0 16 16" aria-hidden="true">
      <path
        fill="none"
        stroke="currentColor"
        stroke-width="1.6"
        stroke-linecap="round"
        stroke-linejoin="round"
        d="M6 3.5 10.5 8 6 12.5"
      />
    </svg>
  );
}
