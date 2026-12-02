import type { JSX } from 'solid-js';
import { SmartLink } from './SmartLink';

export type ButtonVariant = 'primary' | 'secondary';
export type ButtonSize = 'sm' | 'md';

export interface ButtonProps {
  href: string;
  variant?: ButtonVariant;
  size?: ButtonSize;
  leadingIcon?: JSX.Element;
  trailingIcon?: JSX.Element;
  children: JSX.Element;
}

const base =
  'inline-flex items-center gap-2 whitespace-nowrap rounded-control border font-medium transition-colors [&_svg]:size-4';

const variants: Record<ButtonVariant, string> = {
  primary: 'border-transparent bg-accent text-on-accent hover:bg-accent-hover',
  secondary: 'border-line-strong text-text hover:bg-selected',
};

const sizes: Record<ButtonSize, string> = {
  sm: 'h-8 px-3 text-[13px]',
  md: 'h-9 px-4 text-[13.5px]',
};

export function Button(props: ButtonProps) {
  const classes = () => {
    return [base, variants[props.variant ?? 'primary'], sizes[props.size ?? 'md']].join(' ');
  };

  return (
    <SmartLink class={classes()} href={props.href}>
      {props.leadingIcon}
      {props.children}
      {props.trailingIcon}
    </SmartLink>
  );
}
