import { ArrowRightIcon } from '~/components/icons';
import { Button, Card, Heading, Stack, Text } from '~/components/ui';

export interface NoReleaseNoticeProps {
  releasesUrl: string;
}

export function NoReleaseNotice(props: NoReleaseNoticeProps) {
  return (
    <Card tone="highlight">
      <Stack>
        <Heading level={2}>The first release is not available yet</Heading>
        <Text>
          Builds for Windows and Linux will be listed here once the first version is published.
          Release progress is visible on GitHub.
        </Text>
        <div>
          <Button href={props.releasesUrl} variant="secondary" trailingIcon={<ArrowRightIcon />}>
            View releases on GitHub
          </Button>
        </div>
      </Stack>
    </Card>
  );
}
