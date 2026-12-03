import { releases } from 'virtual:releases';
import type { PublishedRelease } from './types';

export { findAsset, releaseTitle } from './select';
export type {
  Architecture,
  PackageFormat,
  Platform,
  PublishedRelease,
  Release,
  ReleaseAsset,
  ReleaseSummary,
} from './types';

export { releases };

export const latestRelease: PublishedRelease | undefined = releases[0];
