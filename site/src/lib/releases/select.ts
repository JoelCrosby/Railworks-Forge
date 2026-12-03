import type { Architecture, Platform, ReleaseAsset, ReleaseSummary } from './types';

export function findAsset(
  release: ReleaseSummary,
  platform: Platform,
  architecture: Architecture = 'x64',
): ReleaseAsset | undefined {
  const builds = release.assets.filter((asset) => {
    return asset.platform === platform && asset.architecture === architecture;
  });
  const installer = builds.find((asset) => asset.format === 'exe');

  return installer ?? builds[0];
}

export function releaseTitle(release: ReleaseSummary): string {
  return release.name === release.tag ? `Version ${release.version}` : release.name;
}
