import { For } from 'solid-js';
import type { Step } from '~/lib/content';

export interface StepListProps {
  steps: Step[];
}

export function StepList(props: StepListProps) {
  return (
    <ol
      class="grid grid-cols-1 overflow-hidden rounded-card border border-line md:grid-cols-3"
      role="list"
    >
      <For each={props.steps}>{(step, index) => <StepItem step={step} number={index() + 1} />}</For>
    </ol>
  );
}

function StepItem(props: { step: Step; number: number }) {
  return (
    <li class="min-w-0 border-line p-5.5 not-last:border-b md:not-last:border-r md:not-last:border-b-0">
      <span class="font-mono text-[11.5px] text-text-faint" aria-hidden="true" data-pagefind-ignore>
        Step {props.number}
      </span>
      <h3 class="mt-2.5 mb-1.5 text-[15px] font-medium">{props.step.title}</h3>
      <p class="text-[13px] text-text-muted">{props.step.description}</p>
    </li>
  );
}
