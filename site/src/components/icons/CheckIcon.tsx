import type { IconProps } from './IconProps';

export function CheckIcon(props: IconProps) {
  return (
    <svg class={props.class} viewBox="0 0 16 16" aria-hidden="true">
      <path
        fill="none"
        stroke="currentColor"
        stroke-width="1.6"
        stroke-linecap="round"
        stroke-linejoin="round"
        d="m3.5 8.5 3 3 6-7"
      />
    </svg>
  );
}
