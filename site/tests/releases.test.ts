import { readFileSync } from 'node:fs';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { fetchReleases } from '../src/lib/releases/github';
import { parseChecksums, parseReleases, withChecksums } from '../src/lib/releases/parse';
import type { GitHubRelease } from '../src/lib/releases/types';

const fixture = (name: string) =>
  readFileSync(new URL(`fixtures/${name}`, import.meta.url), 'utf8');
const githubReleases = JSON.parse(fixture('github-releases.json')) as GitHubRelease[];
const checksumsText = fixture('SHA256SUMS');

describe('parseReleases', () => {
  it('keeps only published stable releases, newest first', () => {
    const tags = parseReleases(githubReleases).map((release) => release.tag);

    expect(tags).toEqual(['v0.2.0', 'v0.1.0']);
  });

  it('returns no releases when GitHub has none', () => {
    expect(parseReleases([])).toEqual([]);
  });

  it('maps package archives to platforms and ignores other assets', () => {
    const [latest] = parseReleases(githubReleases);

    expect(latest.version).toBe('0.2.0');
    expect(latest.name).toBe('Route tools and images');
    expect(latest.assets).toEqual([
      {
        name: 'railworks-forge-0.2.0-win-x64.zip',
        url: 'https://github.com/JoelCrosby/Railworks-Forge/releases/download/v0.2.0/railworks-forge-0.2.0-win-x64.zip',
        size: 43057152,
        platform: 'windows',
        architecture: 'x64',
        format: 'zip',
      },
      {
        name: 'railworks-forge-0.2.0-linux-x64.tar.gz',
        url: 'https://github.com/JoelCrosby/Railworks-Forge/releases/download/v0.2.0/railworks-forge-0.2.0-linux-x64.tar.gz',
        size: 45350912,
        platform: 'linux',
        architecture: 'x64',
        format: 'tar.gz',
      },
    ]);
  });

  it('includes the Windows installer but not the files the app updates from', () => {
    const names = [
      'RailworksForge-0.3.0-full.nupkg',
      'railworks-forge-0.3.0-win-x64-setup.exe',
      'releases.win.json',
    ];
    const assets = names.map((name) => ({ name, browser_download_url: name, size: 1 }));
    const [release] = parseReleases([{ ...githubReleases[1], assets }]);

    expect(release.assets).toEqual([
      {
        name: 'railworks-forge-0.3.0-win-x64-setup.exe',
        url: 'railworks-forge-0.3.0-win-x64-setup.exe',
        size: 1,
        platform: 'windows',
        architecture: 'x64',
        format: 'exe',
      },
    ]);
  });

  it('falls back to the tag when a release has no name', () => {
    const unnamed = { ...githubReleases[1], name: null };

    expect(parseReleases([unnamed])[0].name).toBe('v0.1.0');
  });
});

describe('parseChecksums', () => {
  it('reads text and binary mode lines and lowercases hashes', () => {
    const checksums = parseChecksums(checksumsText);

    expect(checksums.get('railworks-forge-0.2.0-linux-x64.tar.gz')).toBe(
      '3f9a1c07e2b4d5a8c6f1e09b7d23a4c58e6f2b1d9a07c3e4f5b6a7d8e9f0a1b2',
    );
    expect(checksums.get('railworks-forge-0.2.0-win-x64.zip')).toBe(
      'a71e5d2c9b0f3e48d6a1c7b2e9f05d38c4a6b1e7f2d09c3b5a8e6f4d1c2b7a90',
    );
  });

  it('skips lines that are not checksums', () => {
    expect(parseChecksums('not a checksum\n\n').size).toBe(0);
  });
});

describe('withChecksums', () => {
  it('attaches each archive checksum by file name', () => {
    const [latest] = parseReleases(githubReleases);
    const hashes = withChecksums(latest, parseChecksums(checksumsText)).assets.map(
      (asset) => asset.sha256,
    );

    expect(hashes).toEqual([
      'a71e5d2c9b0f3e48d6a1c7b2e9f05d38c4a6b1e7f2d09c3b5a8e6f4d1c2b7a90',
      '3f9a1c07e2b4d5a8c6f1e09b7d23a4c58e6f2b1d9a07c3e4f5b6a7d8e9f0a1b2',
    ]);
  });
});

describe('fetchReleases', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('fetches releases with the token and attaches downloaded checksums', async () => {
    const fetchMock = vi.fn(async (input: string | URL) => {
      const url = String(input);

      return url.endsWith('/SHA256SUMS')
        ? new Response(checksumsText)
        : Response.json(githubReleases);
    });

    vi.stubGlobal('fetch', fetchMock);

    const releases = await fetchReleases({ repository: 'JoelCrosby/Railworks-Forge', token: 't' });
    const [apiUrl, apiInit] = fetchMock.mock.calls[0] as unknown as [string, RequestInit];
    const apiHeaders = new Headers(apiInit.headers);

    expect(apiUrl).toBe(
      'https://api.github.com/repos/JoelCrosby/Railworks-Forge/releases?per_page=100',
    );
    expect(apiHeaders.get('Authorization')).toBe('Bearer t');
    expect(releases[0].assets[0].sha256).toMatch(/^a71e5d/);
    expect(releases[1].assets.every((asset) => asset.sha256 === undefined)).toBe(true);
  });

  it('fails when GitHub returns an error', async () => {
    vi.stubGlobal('fetch', async () => new Response('limited', { status: 403 }));

    await expect(fetchReleases({ repository: 'JoelCrosby/Railworks-Forge' })).rejects.toThrow(
      'GitHub returned 403',
    );
  });
});

describe('sample release data', () => {
  it('has the same shape as parsed GitHub releases', () => {
    const sample = JSON.parse(fixture('releases.json')) as Record<string, unknown>[];
    const [parsed] = parseReleases(githubReleases);
    const parsedAsset = withChecksums(parsed, parseChecksums(checksumsText)).assets[0];
    const sampleAsset = (sample[0].assets as Record<string, unknown>[])[0];

    expect(Object.keys(sample[0]).sort()).toEqual(Object.keys(parsed).sort());
    expect(Object.keys(sampleAsset).sort()).toEqual(Object.keys(parsedAsset).sort());
  });
});
