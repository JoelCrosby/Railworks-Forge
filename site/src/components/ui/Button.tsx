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
  'inline-flex items-center gap-2 whitespace-nowrap rounded-control border font-medium transition-colors [&_svg]:size-3.5';

const variants: Record<ButtonVariant, string> = {
  primary: 'border-transparent bg-white text-ground hover:bg-text-muted',
  secondary: 'border-line-strong text-text hover:border-text-faint hover:bg-panel',
};

const sizes: Record<ButtonSize, string> = {
  sm: 'py-1.5 pr-2.5 pl-3 text-[13px]',
  md: 'py-2.5 pr-3 pl-4 text-[13.5px]',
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
