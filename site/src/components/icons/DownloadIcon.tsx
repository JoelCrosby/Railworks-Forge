import type { IconProps } from './IconProps';

export function DownloadIcon(props: IconProps) {
  return (
    <svg class={props.class} viewBox="0 0 16 16" aria-hidden="true">
      <path
        fill="none"
        stroke="currentColor"
        stroke-width="1.6"
        stroke-linecap="round"
        stroke-linejoin="round"
        d="M8 2.5v8m-3.5-3.5L8 10.5 11.5 7M3 13.5h10"
      />
    </svg>
  );
}
