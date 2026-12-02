import type { JSX } from 'solid-js';

export interface CallToActionProps {
  title: string;
  description: string;
  actions: JSX.Element;
}

export function CallToAction(props: CallToActionProps) {
  return (
    <div class="rounded-card border border-line bg-panel px-5 py-8 sm:px-8">
      <h2 class="text-title font-bold">{props.title}</h2>
      <p class="mt-1.5 mb-5 max-w-[52ch] text-text-muted">{props.description}</p>
      {props.actions}
    </div>
  );
}
