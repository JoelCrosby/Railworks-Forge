import { For } from 'solid-js';
import type { Question } from '~/lib/content';

export interface QuestionListProps {
  questions: Question[];
}

export function QuestionList(props: QuestionListProps) {
  return (
    <div class="border-t border-line">
      <For each={props.questions}>
        {(question, index) => <QuestionItem question={question} open={index() === 0} />}
      </For>
    </div>
  );
}

function QuestionItem(props: { question: Question; open: boolean }) {
  return (
    <details class="group border-b border-line" open={props.open}>
      <summary class="flex cursor-pointer list-none items-center justify-between gap-3 py-4 font-medium [&::-webkit-details-marker]:hidden">
        {props.question.question}
        <span class="text-text-faint group-open:hidden" aria-hidden="true">
          +
        </span>
        <span class="hidden text-text-faint group-open:inline" aria-hidden="true">
          –
        </span>
      </summary>
      <p class="pb-4 text-[13.5px] text-text-muted">{props.question.answer}</p>
    </details>
  );
}
