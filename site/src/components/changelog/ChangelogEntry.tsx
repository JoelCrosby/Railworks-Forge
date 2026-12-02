import { For, Show } from 'solid-js';
import { DownloadIcon } from '~/components/icons';
import { Badge, RichText, SmartLink, TextLink } from '~/components/ui';
import { describeAsset } from '~/lib/download';
import { formatDate } from '~/lib/format';
import { type PublishedRelease, type ReleaseAsset, releaseTitle } from '~/lib/releases';

export interface ChangelogEntryProps {
  release: PublishedRelease;
  latest: boolean;
}

export function ChangelogEntry(props: ChangelogEntryProps) {
  const titleId = () => `release-${props.release.tag}-title`;

  return (
    <article
      class="grid grid-cols-1 gap-x-10 gap-y-3 border-b border-line py-8 last:border-b-0 md:grid-cols-[180px_minmax(0,1fr)]"
      id={props.release.tag}
      aria-labelledby={titleId()}
    >
      <div class="flex flex-wrap items-center gap-2.5 self-start text-[13px] text-text-muted md:sticky md:top-6 md:flex-col md:items-start">
        <time datetime={props.release.publishedAt}>{formatDate(props.release.publishedAt)}</time>
        <Badge>{props.release.tag}</Badge>
        <Show when={props.latest}>
          <Badge tone="success">Latest</Badge>
        </Show>
      </div>
      <div class="max-w-[68ch] min-w-0">
        <h2
          class="mb-3.5 font-display text-2xl font-normal tracking-tight text-text"
          id={titleId()}
        >
          {releaseTitle(props.release)}
        </h2>
        <Show
          when={props.release.notesHtml}
          fallback={<p class="text-[14px] text-text-faint">This release has no notes.</p>}
        >
          <RichText html={props.release.notesHtml} />
        </Show>
        <Show when={props.release.assets.length}>
          <ul
            class="mt-5 flex flex-wrap gap-2"
            role="list"
            aria-label={`Downloads for version ${props.release.version}`}
          >
            <For each={props.release.assets}>{(asset) => <AssetLink asset={asset} />}</For>
          </ul>
        </Show>
        <p class="mt-4 text-[13px] text-text-faint">
          <TextLink href={props.release.url}>
            View version {props.release.version} on GitHub
          </TextLink>
        </p>
      </div>
    </article>
  );
}

function AssetLink(props: { asset: ReleaseAsset }) {
  return (
    <li class="max-w-full">
      <SmartLink
        class="inline-flex max-w-full items-center gap-1.5 rounded-control border border-line-strong px-2.5 py-1 font-mono text-[11.5px] [overflow-wrap:anywhere] text-text-muted transition-colors hover:text-text [&_svg]:size-3 [&_svg]:flex-none"
        href={props.asset.url}
      >
        <DownloadIcon />
        {describeAsset(props.asset)}
      </SmartLink>
    </li>
  );
}
