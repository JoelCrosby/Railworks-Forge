import { For } from 'solid-js';
import type { Feature } from '~/lib/content';
import { FeatureIconTile } from './FeatureIconTile';

export interface FeatureLinksProps {
  label: string;
  features: Feature[];
}

export function FeatureLinks(props: FeatureLinksProps) {
  return (
    <nav class="mb-4" aria-label={props.label}>
      <ul class="grid grid-cols-1 gap-3 md:grid-cols-3" role="list">
        <For each={props.features}>{(feature) => <FeatureLink feature={feature} />}</For>
      </ul>
    </nav>
  );
}

function FeatureLink(props: { feature: Feature }) {
  return (
    <li class="min-w-0">
      <a
        class="flex h-full gap-3 rounded-card border border-line bg-panel p-4 transition-colors hover:border-line-strong"
        href={`#${props.feature.id}`}
      >
        <FeatureIconTile feature={props.feature} />
        <span class="min-w-0">
          <span class="block text-base font-semibold">{props.feature.title}</span>
          <span class="mt-1 block text-text-muted">{props.feature.description}</span>
        </span>
      </a>
    </li>
  );
}
