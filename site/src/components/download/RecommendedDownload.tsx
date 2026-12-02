import { createSignal, For, onMount, Show } from 'solid-js';
import { DownloadIcon } from '~/components/icons';
import { Button, ButtonGroup, Card, Heading, Stack, Text } from '~/components/ui';
import { describeAsset, findBuild, type PlatformBuild } from '~/lib/download';
import { type DetectedPlatform, detectBrowserPlatform } from '~/lib/platform';
import { PlatformIcon } from './PlatformIcon';

export interface RecommendedDownloadProps {
  builds: PlatformBuild[];
}

export function RecommendedDownload(props: RecommendedDownloadProps) {
  // Starts undetected on the server and in the first client render, so hydration matches the prerendered HTML.
  const [platform, setPlatform] = createSignal<DetectedPlatform>('other');

  onMount(() => setPlatform(detectBrowserPlatform()));

  const detectedBuild = () => {
    const detected = platform();

    return detected === 'windows' || detected === 'linux'
      ? findBuild(props.builds, detected)
      : undefined;
  };

  return (
    <Card tone="highlight">
      <Show
        when={detectedBuild()}
        fallback={<PlatformChoice builds={props.builds} isMac={platform() === 'macos'} />}
        keyed
      >
        {(build) => <DetectedDownload build={build} />}
      </Show>
    </Card>
  );
}

function DetectedDownload(props: { build: PlatformBuild }) {
  return (
    <div class="grid grid-cols-[auto_minmax(0,1fr)] items-center gap-4.5 sm:grid-cols-[auto_minmax(0,1fr)_auto]">
      <div class="grid size-11 place-items-center rounded-card bg-accent-ground text-accent-soft">
        <PlatformIcon class="size-5.5" platform={props.build.guide.platform} />
      </div>
      <div class="min-w-0">
        <span class="mb-1.5 block font-mono text-[11px] text-accent-soft">
          Detected: {props.build.guide.label}
        </span>
        <Heading level={2}>
          {props.build.guide.label} {props.build.asset.architecture}
        </Heading>
        <p class="font-mono text-xs break-all text-text-faint">
          {describeAsset(props.build.asset)}
        </p>
      </div>
      <div class="col-span-2 sm:col-span-1">
        <Button href={props.build.asset.url} leadingIcon={<DownloadIcon />}>
          Download for {props.build.guide.label}
        </Button>
      </div>
    </div>
  );
}

function PlatformChoice(props: { builds: PlatformBuild[]; isMac: boolean }) {
  return (
    <Stack>
      <Heading level={2}>Choose a build</Heading>
      <Show
        when={props.isMac}
        fallback={<Text>Select the build for the computer that runs Train Simulator.</Text>}
      >
        <Text>There is no macOS build. Railworks Forge runs on Windows and Linux.</Text>
      </Show>
      <ButtonGroup>
        <For each={props.builds}>{(build) => <PlatformChoiceButton build={build} />}</For>
      </ButtonGroup>
    </Stack>
  );
}

function PlatformChoiceButton(props: { build: PlatformBuild }) {
  return (
    <Button
      href={props.build.asset.url}
      leadingIcon={<PlatformIcon platform={props.build.guide.platform} />}
    >
      Download for {props.build.guide.label}
    </Button>
  );
}
