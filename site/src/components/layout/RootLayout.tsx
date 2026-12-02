import type { JSX } from 'solid-js';
import { Search } from '~/components/search';
import { searchSite } from '~/lib/search';
import { site } from '~/lib/site';
import { SiteFooter } from './SiteFooter';
import { SiteHeader } from './SiteHeader';
import { SiteShell } from './SiteShell';

export interface RootLayoutProps {
  children: JSX.Element;
}

export function RootLayout(props: RootLayoutProps) {
  return (
    <SiteShell
      header={
        <SiteHeader
          name={site.name}
          navigation={site.navigation}
          repositoryUrl={site.repositoryUrl}
          action={site.primaryAction}
          search={<Search labels={site.search} search={searchSite} />}
        />
      }
      footer={<SiteFooter name={site.name} disclaimer={site.disclaimer} groups={site.footer} />}
    >
      {props.children}
    </SiteShell>
  );
}
