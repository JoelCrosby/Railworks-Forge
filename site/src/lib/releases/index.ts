import { releases } from 'virtual:releases';
import type { Release } from './types';

export { findAsset } from './select';
export type { Architecture, ArchiveFormat, Platform, Release, ReleaseAsset } from './types';

export { releases };

export const latestRelease: Release | undefined = releases[0];
