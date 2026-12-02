export interface ImageSource {
  src: string;
  srcset?: string;
  sizes?: string;
  alt: string;
  width: number;
  height: number;
}

export interface Feature {
  title: string;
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
