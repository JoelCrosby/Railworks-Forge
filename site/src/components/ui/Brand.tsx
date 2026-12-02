import { LogoMark } from '~/components/icons';
import { SmartLink } from './SmartLink';

export interface BrandProps {
  name: string;
  href: string;
}

export function Brand(props: BrandProps) {
  return (
    <SmartLink
      class="flex items-center gap-2.5 text-[15px] font-semibold tracking-tight text-text"
      href={props.href}
    >
      <LogoMark class="size-5.5" />
      {props.name}
    </SmartLink>
  );
}
