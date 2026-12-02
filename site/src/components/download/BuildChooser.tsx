import { createSignal, For, onMount, Show } from 'solid-js';
import { DownloadIcon, PackageIcon } from '~/components/icons';
import { Button, Card, ChipPanels, CommandLine, Heading, Stack, Text } from '~/components/ui';
import { describeAsset, describeMissingBuild, type PlatformBuild } from '~/lib/download';
import { type DetectedPlatform, detectBrowserPlatform } from '~/lib/platform';

export interface BuildChooserProps {
  builds: PlatformBuild[];
}

export function BuildChooser(props: BuildChooserProps) {
  // The first build is selected until the page has loaded, so hydration matches the prerendered HTML.
  const [platform, setPlatform] = createSignal(props.builds[0]?.guide.platform);
  const [detected, setDetected] = createSignal<DetectedPlatform>('other');

  onMount(() => {
    const browserPlatform = detectBrowserPlatform();
    const detectedBuild = props.builds.find((build) => build.guide.platform === browserPlatform);

    setDetected(browserPlatform);

    if (detectedBuild) {
      setPlatform(detectedBuild.guide.platform);
    }
  });

  const panels = () => {
    return props.builds.map((build) => {
      return { id: build.guide.platform, label: build.guide.label, build };
    });
  };

  return (
    <Stack>
      <Show when={describeMissingBuild(props.builds, detected())}>
        {(note) => <Text>{note()}</Text>}
      </Show>
      <Show
        when={props.builds.length > 1}
        fallback={<For each={props.builds}>{(build) => <BuildCard build={build} />}</For>}
      >
        <ChipPanels label="Platform" panels={panels()} selected={platform()} onSelect={setPlatform}>
          {(panel) => <BuildCard build={panel.build} />}
        </ChipPanels>
      </Show>
    </Stack>
  );
}

function BuildCard(props: { build: PlatformBuild }) {
  const extractCommand = () => props.build.guide.extractCommand?.(props.build.asset.name);

  return (
    <Card tone="highlight">
      <div class="flex flex-col gap-4">
        <div class="flex flex-wrap items-center gap-4">
          <span class="grid size-10 flex-none place-items-center rounded-control bg-accent-ground text-accent-soft [&_svg]:size-5">
            <PackageIcon />
          </span>
          <div class="min-w-0 flex-[1_1_320px]">
            <Heading level={2}>
              {props.build.guide.label} {props.build.asset.architecture}
            </Heading>
            <p class="font-mono text-xs break-all text-text-muted">
              {describeAsset(props.build.asset)}
            </p>
          </div>
          <Button href={props.build.asset.url} leadingIcon={<DownloadIcon />}>
            Download for {props.build.guide.label}
          </Button>
        </div>
        <Text>{props.build.guide.instructions}</Text>
        <Show when={extractCommand()}>{(command) => <CommandLine command={command()} />}</Show>
      </div>
    </Card>
  );
}
