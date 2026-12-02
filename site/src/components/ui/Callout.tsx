import type { JSX } from 'solid-js';
import { Show } from 'solid-js';
import { InfoIcon, WarningIcon } from '~/components/icons';

export type CalloutTone = 'info' | 'warning';

export interface CalloutProps {
  tone?: CalloutTone;
  children: JSX.Element;
}

const tones: Record<CalloutTone, string> = {
  info: 'border-accent/40 bg-accent-ground text-accent-soft',
  warning: 'border-warning/40 bg-warning-ground text-warning',
};

export function Callout(props: CalloutProps) {
  return (
    <div
      class={`grid grid-cols-[16px_1fr] gap-2.5 rounded-card border px-3.5 py-3 text-[13px] [&_svg]:mt-0.5 [&_svg]:size-4 ${tones[props.tone ?? 'info']}`}
    >
      <Show when={props.tone === 'warning'} fallback={<InfoIcon />}>
        <WarningIcon />
      </Show>
      <div>{props.children}</div>
    </div>
  );
}
