export type Platform = 'windows' | 'linux';
export type Architecture = 'x64' | 'arm64';
export type PackageFormat = 'exe' | 'zip' | 'tar.gz';

export interface ReleaseAsset {
  name: string;
  url: string;
  size: number;
  platform: Platform;
  architecture: Architecture;
  format: PackageFormat;
  sha256?: string;
}

export interface Release {
  tag: string;
  version: string;
  name: string;
  notes: string;
  publishedAt: string;
  url: string;
  assets: ReleaseAsset[];
}

export type ReleaseSummary = Omit<Release, 'notes'>;

export interface PublishedRelease extends ReleaseSummary {
  notesHtml: string;
}

export interface GitHubReleaseAsset {
  name: string;
  browser_download_url: string;
  size: number;
}

export interface GitHubRelease {
  tag_name: string;
  name: string | null;
  body: string | null;
  draft: boolean;
  prerelease: boolean;
  published_at: string | null;
  html_url: string;
  assets: GitHubReleaseAsset[];
}
