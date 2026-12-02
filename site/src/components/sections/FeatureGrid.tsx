import { For } from 'solid-js';
import type { Feature } from '~/lib/content';

export interface FeatureGridProps {
  features: Feature[];
}

const sizes: Record<Feature['size'], { card: string; image: string }> = {
  wide: { card: 'md:col-span-2 lg:col-span-4', image: 'aspect-video md:aspect-[3/1]' },
  narrow: { card: 'lg:col-span-2', image: 'aspect-video' },
};

export function FeatureGrid(props: FeatureGridProps) {
  return (
    <ul class="grid grid-cols-1 gap-3 md:grid-cols-2 lg:grid-cols-6" role="list">
      <For each={props.features}>{(feature) => <FeatureCard feature={feature} />}</For>
    </ul>
  );
}

function FeatureCard(props: { feature: Feature }) {
  return (
    <li
      class={`flex min-w-0 flex-col gap-3.5 rounded-card border border-line bg-panel p-4.5 ${sizes[props.feature.size].card}`}
    >
      <div
        class={`grid place-items-center overflow-hidden rounded-control border border-line bg-panel-raised ${sizes[props.feature.size].image}`}
      >
        <img
          class="max-h-full w-full object-contain"
          src={props.feature.image.src}
          alt={props.feature.image.alt}
          width={props.feature.image.width}
          height={props.feature.image.height}
          loading="lazy"
          decoding="async"
        />
      </div>
      <div>
        <h3 class="text-[14.5px] font-medium">{props.feature.title}</h3>
        <p class="mt-1 text-[13px] text-text-muted">{props.feature.description}</p>
      </div>
    </li>
  );
}
