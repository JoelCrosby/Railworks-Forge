import { CopyButton } from './CopyButton';

export interface CommandLineProps {
  command: string;
}

export function CommandLine(props: CommandLineProps) {
  let code: HTMLElement | undefined;

  return (
    <div class="flex min-w-0 items-center justify-between gap-2.5 rounded-control border border-line bg-sunken py-2 pr-2 pl-3 font-mono text-xs text-text">
      <code
        ref={code}
        class="min-w-0 [scrollbar-width:none] overflow-x-auto whitespace-nowrap before:text-text-faint before:content-['$_']"
      >
        {props.command}
      </code>
      <CopyButton value={props.command} label="Copy command" selectOnFailure={() => code} />
    </div>
  );
}
