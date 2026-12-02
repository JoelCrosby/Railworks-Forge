import type { IconProps } from './IconProps';

export function WarningIcon(props: IconProps) {
  return (
    <svg class={props.class} viewBox="0 0 16 16" aria-hidden="true">
      <path
        fill="none"
        stroke="currentColor"
        stroke-width="1.3"
        stroke-linejoin="round"
        d="M8 2 14.5 13.5h-13z"
      />
      <path
        d="M8 6.5v3.25M8 11.75h.01"
        stroke="currentColor"
        stroke-width="1.5"
        stroke-linecap="round"
      />
    </svg>
  );
}
