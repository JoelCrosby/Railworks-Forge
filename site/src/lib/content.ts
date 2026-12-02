export interface ImageSource {
  src: string;
  srcset?: string;
  lightSrcset?: string;
  sizes?: string;
  alt: string;
  width: number;
  height: number;
}

export type FeatureIcon = 'route' | 'scenario' | 'train' | 'checks';

export type TileTone = 'route' | 'scenario' | 'consist' | 'settings';

export interface Feature {
  title: string;
  icon: FeatureIcon;
  tile: TileTone;
  description: string;
  image: ImageSource;
  size: 'wide' | 'narrow';
}

export interface Step {
  title: string;
  description: string;
}

export interface Question {
  question: string;
  answer: string;
}

export interface SectionCopy {
  label?: string;
  title: string;
  lead?: string;
}
