import { findChecksumsAsset, parseChecksums, parseReleases, withChecksums } from './parse.ts';
import type { GitHubRelease, Release } from './types.ts';

const userAgent = 'railworks-forge-site';

export interface FetchReleasesOptions {
  repository: string;
  token?: string;
}

export async function fetchReleases(options: FetchReleasesOptions): Promise<Release[]> {
  const headers = createHeaders(options.token);
  const response = await fetch(
    `https://api.github.com/repos/${options.repository}/releases?per_page=100`,
    { headers },
  );

  if (!response.ok) {
    throw new Error(`GitHub returned ${response.status} ${response.statusText} for releases`);
  }

  const raw = (await response.json()) as GitHubRelease[];
  const releases = parseReleases(raw);

  return Promise.all(
    releases.map((release) => {
      const source = raw.find((candidate) => candidate.tag_name === release.tag);

      return source ? attachChecksums(release, source) : release;
    }),
  );
}

async function attachChecksums(release: Release, source: GitHubRelease): Promise<Release> {
  const checksumsAsset = findChecksumsAsset(source);

  if (!checksumsAsset) {
    return release;
  }

  const response = await fetch(checksumsAsset.browser_download_url, {
    headers: { 'User-Agent': userAgent },
  });

  if (!response.ok) {
    throw new Error(`Could not download ${checksumsAsset.name} for ${release.tag}`);
  }

  return withChecksums(release, parseChecksums(await response.text()));
}

function createHeaders(token: string | undefined): Headers {
  const headers = new Headers({
    Accept: 'application/vnd.github+json',
    'X-GitHub-Api-Version': '2022-11-28',
    'User-Agent': userAgent,
  });

  if (token) {
    headers.set('Authorization', `Bearer ${token}`);
  }

  return headers;
}
