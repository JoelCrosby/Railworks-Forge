import { For } from 'solid-js';
import { CheckList, Screenshot, TextLink } from '~/components/ui';
import type { Feature } from '~/lib/content';
import { FeatureIconTile } from './FeatureIconTile';

export interface FeatureSectionsProps {
  features: Feature[];
}

const imageSizes =
  '(min-width: 1152px) 704px, (min-width: 1024px) calc(100vw - 448px), (min-width: 640px) calc(100vw - 80px), calc(100vw - 32px)';

export function FeatureSections(props: FeatureSectionsProps) {
  return <For each={props.features}>{(feature) => <FeatureSection feature={feature} />}</For>;
}

function FeatureSection(props: { feature: Feature }) {
  const headingId = () => `${props.feature.id}-heading`;

  return (
    <section
      id={props.feature.id}
      class="grid scroll-mt-4 grid-cols-1 gap-6 border-t border-line py-14 lg:grid-cols-[minmax(0,328px)_minmax(0,1fr)] lg:gap-10"
      aria-labelledby={headingId()}
    >
      <div class="self-start lg:sticky lg:top-8">
        <div class="flex items-center gap-2.5">
          <FeatureIconTile feature={props.feature} />
          <h2 id={headingId()} class="text-title font-bold">
            {props.feature.title}
          </h2>
        </div>
        <p class="mt-3 mb-5 text-base text-text-muted">{props.feature.description}</p>
        <CheckList items={props.feature.points} />
        <ul class="mt-5 flex flex-wrap gap-x-5 gap-y-2" role="list">
          <For each={props.feature.links}>
            {(link) => (
              <li>
                <TextLink href={link.href}>{link.label}</TextLink>
              </li>
            )}
          </For>
        </ul>
      </div>
      <div class="grid min-w-0 gap-4 self-start">
        <For each={props.feature.images}>
          {(image) => <Screenshot image={{ ...image, sizes: imageSizes }} />}
        </For>
      </div>
    </section>
  );
}
