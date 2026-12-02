import type { IconProps } from './IconProps';

export function SearchIcon(props: IconProps) {
  return (
    <svg class={props.class} viewBox="0 0 16 16" aria-hidden="true">
      <g fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round">
        <circle cx="7" cy="7" r="4.5" />
        <path d="m10.5 10.5 3 3" />
      </g>
    </svg>
  );
}
