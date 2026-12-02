import type { Architecture, Platform, Release, ReleaseAsset } from './types';

export function findAsset(
  release: Release,
  platform: Platform,
  architecture: Architecture = 'x64',
): ReleaseAsset | undefined {
  return release.assets.find((asset) => {
    return asset.platform === platform && asset.architecture === architecture;
  });
}
