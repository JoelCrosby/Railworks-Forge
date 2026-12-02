import { ArrowRightIcon } from '~/components/icons';
import { Button, Card, Heading, Stack, Text } from '~/components/ui';

export interface NoReleaseNoticeProps {
  description: string;
  releasesUrl: string;
}

export function NoReleaseNotice(props: NoReleaseNoticeProps) {
  return (
    <Card tone="highlight">
      <Stack>
        <Heading level={2}>The first release is not available yet</Heading>
        <Text>{props.description}</Text>
        <div>
          <Button href={props.releasesUrl} variant="secondary" trailingIcon={<ArrowRightIcon />}>
            View releases on GitHub
          </Button>
        </div>
      </Stack>
    </Card>
  );
}
