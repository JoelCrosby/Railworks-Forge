import type { Component } from 'solid-js';
import { Dynamic } from 'solid-js/web';
import { ListChecksIcon, PackageIcon, RouteIcon, TrainFrontIcon } from '~/components/icons';
import type { IconProps } from '~/components/icons';
import { IconTile } from '~/components/ui';
import type { Feature, FeatureIcon } from '~/lib/content';

const icons: Record<FeatureIcon, Component<IconProps>> = {
  route: RouteIcon,
  train: TrainFrontIcon,
  checks: ListChecksIcon,
  package: PackageIcon,
};

export function FeatureIconTile(props: { feature: Feature }) {
  return (
    <IconTile tone={props.feature.tile}>
      <Dynamic component={icons[props.feature.icon]} />
    </IconTile>
  );
}
