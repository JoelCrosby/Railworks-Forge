import type { JSX } from 'solid-js';
import { GitHubIcon } from '~/components/icons';
import { Brand, Button, Container, LinkList, SmartLink } from '~/components/ui';
import type { SiteLink } from '~/lib/links';

export interface SiteHeaderProps {
  name: string;
  navigation: SiteLink[];
  repositoryUrl: string;
  action: SiteLink;
  search?: JSX.Element;
}

export function SiteHeader(props: SiteHeaderProps) {
  return (
    <header class="relative z-10 border-b border-line">
      <Container>
        <nav class="flex min-h-14 flex-wrap items-center gap-x-5 gap-y-2 py-2.5" aria-label="Main">
          <Brand name={props.name} href="/" />
          <div class="order-last basis-full text-[13px] text-text-muted md:order-none md:basis-auto">
            <LinkList links={props.navigation} layout="row" />
          </div>
          <div class="ml-auto flex items-center gap-2">
            {props.search}
            <SmartLink
              class="hidden h-8 items-center gap-1.5 rounded-control px-2.5 text-[13px] text-text-muted transition-colors hover:bg-selected hover:text-text sm:flex"
              href={props.repositoryUrl}
            >
              <GitHubIcon class="size-4" />
              GitHub
            </SmartLink>
            <Button href={props.action.href} size="sm">
              {props.action.label}
            </Button>
          </div>
        </nav>
      </Container>
    </header>
  );
}
