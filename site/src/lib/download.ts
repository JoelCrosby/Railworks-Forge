import { formatBytes, formatDate } from '~/lib/format';
import type { DetectedPlatform } from '~/lib/platform';
import { findAsset } from '~/lib/releases/select';
import type { Platform, ReleaseAsset, ReleaseSummary } from '~/lib/releases/types';

export interface PlatformGuide {
  platform: Platform;
  label: string;
  instructions: string;
  extractCommand?: (fileName: string) => string;
}

export interface PlatformBuild {
  guide: PlatformGuide;
  asset: ReleaseAsset;
}

export interface Checksum {
  label: string;
  hash: string;
}

export const platformGuides: PlatformGuide[] = [
  {
    platform: 'windows',
    label: 'Windows',
    instructions:
      'Extract the zip archive, open the railworks-forge folder it contains, and run RailworksForge.exe.',
  },
  {
    platform: 'linux',
    label: 'Linux',
    instructions:
      'Extract the archive, open the railworks-forge folder it contains, and run the railworks-forge executable.',
    extractCommand: (fileName) => `tar -xzf ${fileName} && ./railworks-forge/railworks-forge`,
  },
];

export const requirements = [
  'Windows 10 or later, or an x86-64 (x64) Linux distribution',
  'Train Simulator Classic (RailWorks) installed, with its Assets and Content folders',
  "On Linux, Wine, because saving edits runs Train Simulator's serz64.exe",
];

export function describeRelease(release: ReleaseSummary): string {
  return `Released ${formatDate(release.publishedAt)}. Free and open source under the MIT licence.`;
}

export function describeAsset(asset: ReleaseAsset): string {
  return `${asset.name} · ${formatBytes(asset.size)}`;
}

export function checksumEntries(release: ReleaseSummary): Checksum[] {
  return release.assets.flatMap((asset) => {
    return asset.sha256 ? [{ label: asset.name, hash: asset.sha256 }] : [];
  });
}

export function availableBuilds(release: ReleaseSummary): PlatformBuild[] {
  return platformGuides.flatMap((guide) => {
    const asset = findAsset(release, guide.platform);

    return asset ? [{ guide, asset }] : [];
  });
}

export function describeMissingBuild(
  builds: PlatformBuild[],
  detected: DetectedPlatform,
): string | undefined {
  if (detected === 'macos') {
    return 'There is no macOS build. Railworks Forge runs on Windows and Linux.';
  }

  const guide = platformGuides.find((item) => item.platform === detected);
  const hasBuild = builds.some((build) => build.guide.platform === detected);

  return guide && !hasBuild ? `This release has no ${guide.label} build.` : undefined;
}
