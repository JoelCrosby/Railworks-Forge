import { For, Show } from 'solid-js';
import { ChangelogEntry } from '~/components/changelog';
import { NoReleaseNotice } from '~/components/releases';
import { PageMeta } from '~/components/PageMeta';
import { Container, PageHeading, Section } from '~/components/ui';
import { latestRelease, releases } from '~/lib/releases';
import { site } from '~/lib/site';

export default function ChangelogPage() {
  return (
    <>
      <PageMeta
        title="Changelog"
        description="Changes in each release of Railworks Forge, with downloads for every version."
      />
      <Container>
        <PageHeading
          title="Changelog"
          description="Changes in each release of Railworks Forge, newest first."
        />
        <Section>
          <Show
            when={releases.length}
            fallback={
              <NoReleaseNotice
                description="Release notes will be listed here once the first version is published. Release progress is visible on GitHub."
                releasesUrl={`${site.repositoryUrl}/releases`}
              />
            }
          >
            <For each={releases}>
              {(release) => <ChangelogEntry release={release} latest={release === latestRelease} />}
            </For>
          </Show>
        </Section>
      </Container>
    </>
  );
}
