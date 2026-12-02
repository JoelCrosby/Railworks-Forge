import { For } from 'solid-js';
import type { Step } from '~/lib/content';

export interface StepListProps {
  steps: Step[];
}

export function StepList(props: StepListProps) {
  return (
    <ol
      class="grid grid-cols-1 overflow-hidden rounded-card border border-line bg-panel md:grid-cols-3"
      role="list"
    >
      <For each={props.steps}>{(step, index) => <StepItem step={step} number={index() + 1} />}</For>
    </ol>
  );
}

function StepItem(props: { step: Step; number: number }) {
  return (
    <li class="min-w-0 border-line p-5 not-last:border-b md:not-last:border-r md:not-last:border-b-0">
      <span class="text-xs font-semibold text-text-muted" aria-hidden="true" data-pagefind-ignore>
        Step {props.number}
      </span>
      <h3 class="mt-2 mb-1 text-base font-semibold">{props.step.title}</h3>
      <p class="text-text-muted">{props.step.description}</p>
    </li>
  );
}
