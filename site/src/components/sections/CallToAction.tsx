import type { JSX } from 'solid-js';

export interface CallToActionProps {
  title: string;
  description: string;
  actions: JSX.Element;
}

export function CallToAction(props: CallToActionProps) {
  return (
    <div class="rounded-frame border border-line bg-[radial-gradient(120%_140%_at_100%_100%,var(--color-accent-ground)_0%,var(--color-panel)_55%)] px-5 py-12 sm:px-14">
      <h2 class="font-display text-heading font-light">{props.title}</h2>
      <p class="mt-3 mb-6 max-w-[46ch] text-[15px] text-text-muted">{props.description}</p>
      {props.actions}
    </div>
  );
}
