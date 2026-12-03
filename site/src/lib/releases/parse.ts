import type {
  Architecture,
  GitHubRelease,
  GitHubReleaseAsset,
  PackageFormat,
  Platform,
  Release,
  ReleaseAsset,
} from './types';

export const checksumsAssetName = 'SHA256SUMS';

const packagePattern =
  /^railworks-forge-.+-(?<platform>win|linux)-(?<architecture>x64|arm64)(?:-setup)?\.(?<format>exe|zip|tar\.gz)$/;

const checksumLinePattern = /^(?<hash>[a-f\d]{64}) [ *](?<name>.+)$/i;

const platforms: Record<string, Platform> = {
  win: 'windows',
  linux: 'linux',
};

export function parseReleases(releases: GitHubRelease[]): Release[] {
  return releases
    .filter(isPublishedStable)
    .map(toRelease)
    .sort((a, b) => b.publishedAt.localeCompare(a.publishedAt));
}

export function findChecksumsAsset(release: GitHubRelease): GitHubReleaseAsset | undefined {
  return release.assets.find((asset) => asset.name === checksumsAssetName);
}

export function parseChecksums(text: string): Map<string, string> {
  const checksums = new Map<string, string>();

  for (const line of text.split('\n')) {
    const match = checksumLinePattern.exec(line.trim());

    if (match?.groups) {
      checksums.set(match.groups.name, match.groups.hash.toLowerCase());
    }
  }

  return checksums;
}

export function withChecksums(release: Release, checksums: Map<string, string>): Release {
  const assets = release.assets.map((asset) => {
    return { ...asset, sha256: checksums.get(asset.name) };
  });

  return { ...release, assets };
}

function isPublishedStable(release: GitHubRelease): release is GitHubRelease & {
  published_at: string;
} {
  return !release.draft && !release.prerelease && release.published_at !== null;
}

function toRelease(release: GitHubRelease & { published_at: string }): Release {
  const version = release.tag_name.replace(/^v/, '');

  return {
    tag: release.tag_name,
    version,
    name: release.name || release.tag_name,
    notes: release.body ?? '',
    publishedAt: release.published_at,
    url: release.html_url,
    assets: release.assets.flatMap(toReleaseAsset),
  };
}

function toReleaseAsset(asset: GitHubReleaseAsset): ReleaseAsset[] {
  const groups = packagePattern.exec(asset.name)?.groups;

  if (!groups) {
    return [];
  }

  return [
    {
      name: asset.name,
      url: asset.browser_download_url,
      size: asset.size,
      platform: platforms[groups.platform],
      architecture: groups.architecture as Architecture,
      format: groups.format as PackageFormat,
    },
  ];
}
