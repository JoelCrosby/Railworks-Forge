import type { IconProps } from './IconProps';

export function InfoIcon(props: IconProps) {
  return (
    <svg class={props.class} viewBox="0 0 16 16" aria-hidden="true">
      <circle cx="8" cy="8" r="6.5" fill="none" stroke="currentColor" stroke-width="1.3" />
      <path d="M8 7v4M8 5h.01" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" />
    </svg>
  );
}
