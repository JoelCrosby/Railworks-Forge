import type { IconProps } from './IconProps';

export function LinuxIcon(props: IconProps) {
  return (
    <svg class={props.class} viewBox="0 0 24 24" aria-hidden="true">
      <path
        fill="none"
        stroke="currentColor"
        stroke-width="1.6"
        stroke-linejoin="round"
        d="M12 3c-2.3 0-3.6 1.9-3.6 4.3 0 1.6-.4 2.6-1.4 4C5.6 13.2 5 15 5.6 17c-1 .6-1.6 1.5-.9 2.3.8.8 2.4.3 3.6 1 1.3.6 2.6.7 3.7.7s2.4-.1 3.7-.7c1.2-.7 2.8-.2 3.6-1 .7-.8.1-1.7-.9-2.3.6-2-.1-3.8-1.4-5.7-1-1.4-1.4-2.4-1.4-4C15.6 4.9 14.3 3 12 3Z"
      />
      <circle cx="10.4" cy="8" r=".8" fill="currentColor" />
      <circle cx="13.6" cy="8" r=".8" fill="currentColor" />
    </svg>
  );
}
