import { For } from 'solid-js';
import { SmartLink } from '~/components/ui';
import type { FeatureSummary } from '~/lib/content';

export interface FeatureCardsProps {
  features: FeatureSummary[];
}

export function FeatureCards(props: FeatureCardsProps) {
  return (
    <ul class="grid grid-cols-1 gap-3 sm:grid-cols-2 lg:grid-cols-4" role="list">
      <For each={props.features}>{(feature) => <FeatureCard feature={feature} />}</For>
    </ul>
  );
}

function FeatureCard(props: { feature: FeatureSummary }) {
  return (
    <li class="min-w-0">
      <SmartLink
        class="block h-full rounded-card border border-line bg-panel p-4 transition-colors hover:border-line-strong"
        href={props.feature.href}
      >
        <h3 class="text-base font-semibold">{props.feature.title}</h3>
        <p class="mt-1 text-text-muted">{props.feature.description}</p>
      </SmartLink>
    </li>
  );
}
