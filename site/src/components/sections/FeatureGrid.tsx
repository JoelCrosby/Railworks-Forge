import { For } from 'solid-js';
import type { Component } from 'solid-js';
import { ListChecksIcon, ListEndIcon, RouteIcon, TrainFrontIcon } from '~/components/icons';
import type { IconProps } from '~/components/icons';
import { IconTile } from '~/components/ui';
import type { Feature, FeatureIcon } from '~/lib/content';

export interface FeatureGridProps {
  features: Feature[];
}

interface FeatureLayout {
  card: string;
  frame: string;
  imageSizes: string;
}

const layouts: Record<Feature['size'], FeatureLayout> = {
  wide: {
    card: 'md:col-span-2 lg:col-span-4',
    frame: 'aspect-video md:aspect-[3/1]',
    imageSizes:
      '(min-width: 1152px) 671px, (min-width: 1024px) calc(67vw - 97px), (min-width: 640px) calc(100vw - 120px), calc(100vw - 72px)',
  },
  narrow: {
    card: 'lg:col-span-2',
    frame: 'aspect-video',
    imageSizes:
      '(min-width: 1152px) 310px, (min-width: 1024px) calc(33vw - 75px), (min-width: 768px) calc(50vw - 86px), calc(100vw - 72px)',
  },
};

const icons: Record<FeatureIcon, Component<IconProps>> = {
  route: RouteIcon,
  scenario: ListEndIcon,
  train: TrainFrontIcon,
  checks: ListChecksIcon,
};

export function FeatureGrid(props: FeatureGridProps) {
  return (
    <ul class="grid grid-cols-1 gap-3 md:grid-cols-2 lg:grid-cols-6" role="list">
      <For each={props.features}>{(feature) => <FeatureCard feature={feature} />}</For>
    </ul>
  );
}

function FeatureCard(props: { feature: Feature }) {
  const layout = () => layouts[props.feature.size];
  const Icon = icons[props.feature.icon];

  return (
    <li
      class={`flex min-w-0 flex-col gap-3 rounded-card border border-line bg-panel p-4 ${layout().card}`}
    >
      <div class="flex items-center gap-2.5">
        <IconTile tone={props.feature.tile}>
          <Icon />
        </IconTile>
        <h3 class="text-base font-semibold">{props.feature.title}</h3>
      </div>
      <div
        class={`relative overflow-hidden rounded-control border border-line bg-sunken ${layout().frame}`}
      >
        <img
          class="absolute inset-0 size-full object-contain"
          src={props.feature.image.src}
          srcset={props.feature.image.srcset}
          sizes={layout().imageSizes}
          alt={props.feature.image.alt}
          width={props.feature.image.width}
          height={props.feature.image.height}
          loading="lazy"
          decoding="async"
        />
      </div>
      <p class="text-text-muted">{props.feature.description}</p>
    </li>
  );
}
