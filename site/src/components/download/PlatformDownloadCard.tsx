import { Show } from 'solid-js';
import { DownloadIcon } from '~/components/icons';
import { Button, Card, CommandLine, Heading, Stack, Text } from '~/components/ui';
import { describeAsset, type PlatformBuild } from '~/lib/download';
import { PlatformIcon } from './PlatformIcon';

export interface PlatformDownloadCardProps {
  build: PlatformBuild;
}

export function PlatformDownloadCard(props: PlatformDownloadCardProps) {
  const extractCommand = () => props.build.guide.extractCommand?.(props.build.asset.name);

  return (
    <Card>
      <Stack gap="sm">
        <div class="flex items-center gap-2.5">
          <PlatformIcon class="size-4.5 text-text-muted" platform={props.build.guide.platform} />
          <div class="flex-1">
            <Heading level={3}>{props.build.guide.label}</Heading>
          </div>
          <span class="font-mono text-[11px] text-text-faint">
            {props.build.asset.architecture}
          </span>
        </div>
        <Text>{props.build.guide.instructions}</Text>
        <Show when={extractCommand()}>{(command) => <CommandLine command={command()} />}</Show>
        <div class="flex items-center justify-between gap-2.5 border-t border-line pt-2.5 font-mono text-[11.5px] text-text-muted">
          <span class="min-w-0 break-all">{describeAsset(props.build.asset)}</span>
          <Button
            href={props.build.asset.url}
            variant="secondary"
            size="sm"
            leadingIcon={<DownloadIcon />}
          >
            Download
          </Button>
        </div>
      </Stack>
    </Card>
  );
}
