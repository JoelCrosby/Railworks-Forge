import { type JSX, splitProps } from 'solid-js';
import { Callout } from '~/components/ui';

type ElementProps<T extends keyof JSX.IntrinsicElements> = JSX.IntrinsicElements[T];

function withClass(base: string, extra: string | undefined): string {
  return extra ? `${base} ${extra}` : base;
}

function Heading2(props: ElementProps<'h2'>) {
  const [local, rest] = splitProps(props, ['class']);

  return (
    <h2
      {...rest}
      class={withClass(
        'mt-10 mb-3 scroll-mt-6 text-lg font-semibold tracking-tight text-text',
        local.class,
      )}
    />
  );
}

function Heading3(props: ElementProps<'h3'>) {
  const [local, rest] = splitProps(props, ['class']);

  return (
    <h3
      {...rest}
      class={withClass('mt-7 mb-2 scroll-mt-6 text-[15px] font-semibold text-text', local.class)}
    />
  );
}

function Paragraph(props: ElementProps<'p'>) {
  const [local, rest] = splitProps(props, ['class']);

  return <p {...rest} class={withClass('my-3', local.class)} />;
}

function Link(props: ElementProps<'a'>) {
  const [local, rest] = splitProps(props, ['class']);

  return (
    <a
      {...rest}
      class={withClass(
        'text-accent-soft underline decoration-accent-soft/40 underline-offset-2 hover:decoration-accent-soft',
        local.class,
      )}
    />
  );
}

function UnorderedList(props: ElementProps<'ul'>) {
  const [local, rest] = splitProps(props, ['class']);

  return <ul {...rest} class={withClass('my-3 list-disc space-y-1.5 pl-5', local.class)} />;
}

function OrderedList(props: ElementProps<'ol'>) {
  const [local, rest] = splitProps(props, ['class']);

  return <ol {...rest} class={withClass('my-3 list-decimal space-y-1.5 pl-5', local.class)} />;
}

function Strong(props: ElementProps<'strong'>) {
  const [local, rest] = splitProps(props, ['class']);

  return <strong {...rest} class={withClass('font-medium text-text', local.class)} />;
}

function InlineCode(props: ElementProps<'code'>) {
  const [local, rest] = splitProps(props, ['class']);

  return (
    <code
      {...rest}
      class={withClass(
        'rounded-[3px] border border-line bg-panel-raised px-1 py-px font-mono text-[0.85em] text-accent-soft [pre_&]:border-0 [pre_&]:bg-transparent [pre_&]:p-0 [pre_&]:text-inherit',
        local.class,
      )}
    />
  );
}

function CodeBlock(props: ElementProps<'pre'>) {
  const [local, rest] = splitProps(props, ['class']);

  return (
    <pre
      {...rest}
      class={withClass(
        'my-4 overflow-x-auto rounded-card border border-line p-4 font-mono text-[12.5px] leading-relaxed',
        local.class,
      )}
    />
  );
}

function Table(props: ElementProps<'table'>) {
  const [local, rest] = splitProps(props, ['class']);

  return (
    <div class="my-4 overflow-x-auto rounded-card border border-line">
      <table
        {...rest}
        class={withClass('w-full border-collapse text-left text-[13px]', local.class)}
      />
    </div>
  );
}

function TableHeader(props: ElementProps<'th'>) {
  const [local, rest] = splitProps(props, ['class']);

  return (
    <th
      {...rest}
      class={withClass('border-b border-line px-3 py-2 font-medium text-text', local.class)}
    />
  );
}

function TableCell(props: ElementProps<'td'>) {
  const [local, rest] = splitProps(props, ['class']);

  return (
    <td
      {...rest}
      class={withClass(
        'border-b border-line px-3 py-2 align-top [tr:last-child_&]:border-b-0',
        local.class,
      )}
    />
  );
}

function Keyboard(props: ElementProps<'kbd'>) {
  const [local, rest] = splitProps(props, ['class']);

  return (
    <kbd
      {...rest}
      class={withClass(
        'rounded-[3px] border border-line-strong px-1 font-mono text-[0.8em] text-text',
        local.class,
      )}
    />
  );
}

export const mdxComponents = {
  h2: Heading2,
  h3: Heading3,
  p: Paragraph,
  a: Link,
  ul: UnorderedList,
  ol: OrderedList,
  strong: Strong,
  code: InlineCode,
  pre: CodeBlock,
  table: Table,
  th: TableHeader,
  td: TableCell,
  kbd: Keyboard,
  Callout,
};
