import { createAsync } from '@solidjs/router';
import { type Component, lazy } from 'solid-js';
import { PageMeta } from '~/components/PageMeta';
import {
  type DocGroup,
  type DocHeading,
  type DocPage,
  findDocGroup,
  findNeighbours,
  loadDoc,
} from '~/lib/docs';
import { DocsContent } from './DocsContent';
import { DocsContents } from './DocsContents';
import { DocsHeader } from './DocsHeader';
import { DocsLayout } from './DocsLayout';
import { DocsMobileNavigation } from './DocsMobileNavigation';
import { DocsNavigation } from './DocsNavigation';
import { DocsPager } from './DocsPager';

export interface DocsPageProps {
  page: DocPage;
  groups: DocGroup[];
}

interface LoadedDoc {
  Content: Component;
  headings: () => DocHeading[] | undefined;
}

// The component is loaded with lazy() rather than createAsync, because a resource value is
// serialised into the prerendered HTML and a component function cannot be.
function useDoc(page: DocPage): LoadedDoc {
  const module = loadDoc(page);

  return {
    Content: lazy(() => module),
    headings: createAsync(async () => (await module).headings),
  };
}

export function DocsPage(props: DocsPageProps) {
  const doc = useDoc(props.page);

  return (
    <>
      <PageMeta title={props.page.title} description={props.page.description} />
      <DocsLayout
        navigation={<DocsNavigation groups={props.groups} current={props.page} />}
        mobileNavigation={
          <DocsMobileNavigation label="Documentation menu">
            <DocsNavigation groups={props.groups} current={props.page} />
          </DocsMobileNavigation>
        }
        contents={<DocsContents headings={doc.headings() ?? []} />}
      >
        <DocsHeader
          section={findDocGroup(props.page)?.title}
          title={props.page.title}
          description={props.page.description}
        />
        <DocsContent content={doc.Content} />
        <DocsPager neighbours={findNeighbours(props.page)} />
      </DocsLayout>
    </>
  );
}
