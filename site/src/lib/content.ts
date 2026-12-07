import type { SiteLink } from './links';

export interface ImageSource {
  src: string;
  srcset?: string;
  lightSrcset?: string;
  sizes?: string;
  alt: string;
  width: number;
  height: number;
}

export type FeatureIcon = 'route' | 'train' | 'checks' | 'package';

export type TileTone = 'route' | 'scenario' | 'consist' | 'settings';

export interface Feature {
  id: string;
  title: string;
  icon: FeatureIcon;
  tile: TileTone;
  description: string;
  points: string[];
  links: SiteLink[];
  images: ImageSource[];
}

export interface FeatureSummary {
  title: string;
  description: string;
  href: string;
}

export interface SectionCopy {
  title: string;
  lead?: string;
}
