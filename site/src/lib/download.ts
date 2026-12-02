import { formatBytes, formatDate } from '~/lib/format';
import { findAsset } from '~/lib/releases/select';
import type { Platform, Release, ReleaseAsset } from '~/lib/releases/types';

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
  "On Linux, Wine is required to convert XML files back to BIN, which uses Train Simulator's serz64.exe",
];

export function describeRelease(release: Release): string {
  return `Version ${release.version} · ${formatDate(release.publishedAt)}`;
}

export function describeAsset(asset: ReleaseAsset): string {
  return `${asset.name} · ${formatBytes(asset.size)}`;
}

export function checksumEntries(release: Release): Checksum[] {
  return release.assets.flatMap((asset) => {
    return asset.sha256 ? [{ label: asset.name, hash: asset.sha256 }] : [];
  });
}

export function availableBuilds(release: Release): PlatformBuild[] {
  return platformGuides.flatMap((guide) => {
    const asset = findAsset(release, guide.platform);

    return asset ? [{ guide, asset }] : [];
  });
}

export function findBuild(builds: PlatformBuild[], platform: Platform): PlatformBuild | undefined {
  return builds.find((build) => build.guide.platform === platform);
}
