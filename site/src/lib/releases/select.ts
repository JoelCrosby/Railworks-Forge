import type { Architecture, Platform, ReleaseAsset, ReleaseSummary } from './types';

export function findAsset(
  release: ReleaseSummary,
  platform: Platform,
  architecture: Architecture = 'x64',
): ReleaseAsset | undefined {
  return release.assets.find((asset) => {
    return asset.platform === platform && asset.architecture === architecture;
  });
}

export function releaseTitle(release: ReleaseSummary): string {
  return release.name === release.tag ? `Version ${release.version}` : release.name;
}
