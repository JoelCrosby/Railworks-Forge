declare module 'virtual:releases' {
  import type { PublishedRelease } from '~/lib/releases/types';

  export const releases: PublishedRelease[];
}
