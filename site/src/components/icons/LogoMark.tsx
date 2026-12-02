import type { IconProps } from './IconProps';

export function LogoMark(props: IconProps) {
  return (
    <svg class={props.class} viewBox="0 0 256 256" aria-hidden="true">
      <rect class="fill-brand" x="16" y="16" width="224" height="224" rx="52" />
      <path
        fill="#fff"
        d="M98 60H158Q168 60 168 70V100Q168 106 160 108L140 114V156Q140 166 150 170L192 182Q198 184 198 190V196H58V190Q58 184 64 182L106 170Q116 166 116 156V114L96 108Q88 106 88 100V70Q88 60 98 60Z"
      />
    </svg>
  );
}
