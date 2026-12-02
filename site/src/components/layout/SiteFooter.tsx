import { For } from 'solid-js';
import { Brand, Container, LinkList } from '~/components/ui';
import type { LinkGroup } from '~/lib/links';

export interface SiteFooterProps {
  name: string;
  disclaimer: string;
  groups: LinkGroup[];
}

export function SiteFooter(props: SiteFooterProps) {
  return (
    <footer class="border-t border-line">
      <Container>
        <div class="grid grid-cols-2 gap-6 py-9 text-[13px] text-text-muted md:grid-cols-[1.4fr_repeat(3,1fr)]">
          <div class="col-span-2 md:col-span-1">
            <Brand name={props.name} href="/" />
            <p class="mt-3 max-w-[40ch] text-xs text-text-faint">{props.disclaimer}</p>
          </div>
          <For each={props.groups}>{(group) => <FooterGroup group={group} />}</For>
        </div>
      </Container>
    </footer>
  );
}

function FooterGroup(props: { group: LinkGroup }) {
  return (
    <div>
      <h2 class="mb-2.5 text-xs font-medium text-text">{props.group.title}</h2>
      <LinkList links={props.group.links} layout="column" />
    </div>
  );
}
