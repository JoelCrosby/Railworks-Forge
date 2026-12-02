import { Show } from 'solid-js';
import { BuildChooser } from '~/components/download';
import { PageMeta } from '~/components/PageMeta';
import { NoReleaseNotice } from '~/components/releases';
import {
  Badge,
  Callout,
  CheckList,
  ChecksumList,
  Container,
  Grid,
  PageHeading,
  Section,
  Subsection,
  Text,
  TextLink,
} from '~/components/ui';
import { availableBuilds, checksumEntries, describeRelease, requirements } from '~/lib/download';
import { latestRelease, type ReleaseSummary } from '~/lib/releases';
import { site } from '~/lib/site';

const releasesUrl = `${site.repositoryUrl}/releases`;

export default function DownloadPage() {
  return (
    <>
      <PageMeta
        title="Download"
        description="Download Railworks Forge for Windows or Linux. Free and open source under the MIT licence."
      />
      <Container>
        <Show when={latestRelease} fallback={<NoReleaseLayout />} keyed>
          {(release) => <ReleaseLayout release={release} />}
        </Show>
      </Container>
    </>
  );
}

function ReleaseLayout(props: { release: ReleaseSummary }) {
  const builds = availableBuilds(props.release);
  const checksums = checksumEntries(props.release);

  return (
    <>
      <PageHeading
        title="Download Railworks Forge"
        badges={<ReleaseBadges release={props.release} />}
        description={describeRelease(props.release)}
      />
      <Section>
        <Show
          when={builds.length}
          fallback={
            <Callout>
              The archives for this release are not available yet. Earlier versions are listed on{' '}
              <TextLink href={releasesUrl}>GitHub</TextLink>.
            </Callout>
          }
        >
          <BuildChooser builds={builds} />
        </Show>
      </Section>
      <Section divided>
        <Grid columns={2}>
          <Subsection title="Requirements">
            <CheckList items={requirements} />
            <Callout tone="warning">
              Windows may show a "Windows protected your PC" message the first time the application
              runs, because the builds are not code-signed. Select More info, then Run anyway.
            </Callout>
          </Subsection>
          <Subsection title="Checksums (SHA-256)">
            <Show
              when={checksums.length}
              fallback={<Text>This release does not include checksums.</Text>}
            >
              <ChecksumList entries={checksums} />
            </Show>
            <Text tone="faint">
              Earlier versions are listed on the <TextLink href="/changelog">changelog</TextLink>{' '}
              and on <TextLink href={releasesUrl}>GitHub</TextLink>.
            </Text>
          </Subsection>
        </Grid>
      </Section>
    </>
  );
}

function ReleaseBadges(props: { release: ReleaseSummary }) {
  return (
    <>
      <Badge>{props.release.tag}</Badge>
      <Badge tone="success">Latest</Badge>
    </>
  );
}

function NoReleaseLayout() {
  return (
    <>
      <PageHeading
        title="Download Railworks Forge"
        description="Railworks Forge is free and open source under the MIT licence, with builds for Windows and Linux."
      />
      <Section>
        <NoReleaseNotice
          description="Builds for Windows and Linux will be listed here once the first version is published. Release progress is visible on GitHub."
          releasesUrl={releasesUrl}
        />
      </Section>
    </>
  );
}
