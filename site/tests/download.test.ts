import { readFileSync } from 'node:fs';
import { describe, expect, it } from 'vitest';
import {
  availableBuilds,
  checksumEntries,
  describeAsset,
  describeMissingBuild,
  describeRelease,
  platformGuides,
} from '../src/lib/download';
import { formatBytes, formatDate } from '../src/lib/format';
import { type DetectedPlatform, detectPlatform, type PlatformSignals } from '../src/lib/platform';
import { releaseTitle } from '../src/lib/releases/select';
import type { Release } from '../src/lib/releases/types';

const [latest, previous] = JSON.parse(
  readFileSync(new URL('fixtures/releases.json', import.meta.url), 'utf8'),
) as Release[];

const linuxOnly: Release = {
  ...latest,
  assets: latest.assets.filter((asset) => asset.platform === 'linux'),
};

describe('detectPlatform', () => {
  const cases: [string, PlatformSignals, DetectedPlatform][] = [
    ['Windows', { userAgent: 'Mozilla/5.0 (Windows NT 10.0; Win64; x64)' }, 'windows'],
    ['Windows on ARM', { userAgent: 'Mozilla/5.0 (Windows NT 10.0; ARM64)' }, 'windows'],
    ['Linux x64', { userAgent: 'Mozilla/5.0 (X11; Linux x86_64)' }, 'linux'],
    [
      'Linux from the platform hint',
      { platformHint: 'Linux', userAgent: 'Mozilla/5.0 (X11; Linux x86_64)' },
      'linux',
    ],
    ['Linux on ARM', { userAgent: 'Mozilla/5.0 (X11; Linux aarch64)' }, 'other'],
    ['macOS', { userAgent: 'Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7)' }, 'macos'],
    [
      'iPadOS with a desktop user agent',
      { userAgent: 'Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7)', maxTouchPoints: 5 },
      'other',
    ],
    [
      'ChromeOS',
      { platformHint: 'Chrome OS', userAgent: 'Mozilla/5.0 (X11; CrOS x86_64)' },
      'other',
    ],
    ['Android', { userAgent: 'Mozilla/5.0 (Linux; Android 15; Pixel 9)' }, 'other'],
    ['iPhone', { userAgent: 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X)' }, 'other'],
    ['an unknown client', { userAgent: 'curl/8.10.1' }, 'other'],
  ];

  it.each(cases)('treats %s as the expected platform', (_name, signals, expected) => {
    expect(detectPlatform(signals)).toBe(expected);
  });
});

describe('download helpers', () => {
  it('lists a build for each platform with an archive', () => {
    const platforms = availableBuilds(latest).map((build) => build.guide.platform);

    expect(platforms).toEqual(['windows', 'linux']);
  });

  it('omits platforms a release has no archive for', () => {
    const builds = availableBuilds(linuxOnly);

    expect(builds.map((build) => build.guide.platform)).toEqual(['linux']);
  });

  it('lists no builds for a release without archives', () => {
    expect(availableBuilds({ ...latest, assets: [] })).toEqual([]);
  });

  it('explains when the detected platform has no build', () => {
    const allBuilds = availableBuilds(latest);
    const linuxBuilds = availableBuilds(linuxOnly);

    expect(describeMissingBuild(linuxBuilds, 'windows')).toBe('This release has no Windows build.');
    expect(describeMissingBuild(allBuilds, 'macos')).toContain('There is no macOS build.');
    expect(describeMissingBuild(allBuilds, 'windows')).toBeUndefined();
    expect(describeMissingBuild(linuxBuilds, 'other')).toBeUndefined();
  });

  it('builds the Linux extract command from the archive name', () => {
    const linux = platformGuides.find((guide) => guide.platform === 'linux');

    expect(linux?.extractCommand?.('railworks-forge-0.2.0-linux-x64.tar.gz')).toBe(
      'tar -xzf railworks-forge-0.2.0-linux-x64.tar.gz && ./railworks-forge/railworks-forge',
    );
  });

  it('describes the release and its archives', () => {
    expect(describeRelease(latest)).toBe(
      'Released 28 November 2026. Free and open source under the MIT licence.',
    );
    expect(describeAsset(latest.assets[0])).toBe('railworks-forge-0.2.0-win-x64.zip · 41.1 MB');
  });

  it('lists checksums only for archives that have one', () => {
    expect(checksumEntries(latest)).toHaveLength(2);
    expect(checksumEntries(previous)).toEqual([]);
  });

  it('formats sizes in megabytes', () => {
    expect(formatBytes(45350912)).toBe('43.3 MB');
  });

  it('formats dates in UTC', () => {
    expect(formatDate('2026-11-28T23:30:00Z')).toBe('28 November 2026');
  });
});

describe('releaseTitle', () => {
  it('uses the release name when it differs from the tag', () => {
    expect(releaseTitle(latest)).toBe('Route tools and images');
  });

  it('describes the version when the name is only the tag', () => {
    expect(releaseTitle(previous)).toBe('Version 0.1.0');
  });
});
