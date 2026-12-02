import { Match, Switch } from 'solid-js';
import { LinuxIcon, WindowsIcon } from '~/components/icons';
import type { Platform } from '~/lib/releases';

export interface PlatformIconProps {
  platform: Platform;
  class?: string;
}

export function PlatformIcon(props: PlatformIconProps) {
  return (
    <Switch>
      <Match when={props.platform === 'windows'}>
        <WindowsIcon class={props.class} />
      </Match>
      <Match when={props.platform === 'linux'}>
        <LinuxIcon class={props.class} />
      </Match>
    </Switch>
  );
}
