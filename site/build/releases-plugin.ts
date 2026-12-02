import { readFile } from 'node:fs/promises';
import type { Plugin } from 'vite';
import { fetchReleases } from '../src/lib/releases/github.ts';
import type { PublishedRelease, Release } from '../src/lib/releases/types.ts';
import { renderReleaseNotes } from './release-notes.ts';

export interface ReleasesPluginOptions {
  repository: string;
  token?: string;
  fixturePath?: string;
}

const moduleId = 'virtual:releases';
const resolvedModuleId = `\0${moduleId}`;

export function releasesPlugin(options: ReleasesPluginOptions): Plugin {
  let releases: Promise<PublishedRelease[]> | undefined;
  let isBuild = false;

  return {
    name: 'railworks-forge:releases',
    configResolved(config) {
      isBuild = config.command === 'build';
    },
    resolveId(id) {
      return id === moduleId ? resolvedModuleId : undefined;
    },
    async load(id) {
      if (id !== resolvedModuleId) {
        return undefined;
      }

      // SolidStart builds the client and server separately; both must see the same release list.
      releases ??= loadReleases(options, isBuild, this.warn.bind(this)).then((loaded) => {
        return publishReleases(loaded, `https://github.com/${options.repository}`);
      });

      return `export const releases = ${JSON.stringify(await releases)};`;
    },
  };
}

async function loadReleases(
  options: ReleasesPluginOptions,
  isBuild: boolean,
  warn: (message: string) => void,
): Promise<Release[]> {
  if (options.fixturePath) {
    // Sample data must never reach the live site, and CI builds are the ones that get deployed.
    if (isBuild && process.env.CI) {
      throw new Error('RELEASES_FIXTURE cannot be used for CI builds.');
    }

    warn(`Using sample release data from ${options.fixturePath}`);

    return JSON.parse(await readFile(options.fixturePath, 'utf8')) as Release[];
  }

  try {
    return await fetchReleases(options);
  } catch (error) {
    // A build without release data would publish a site with no downloads, so only dev tolerates it.
    if (isBuild) {
      throw error;
    }

    warn(`Could not load releases, continuing with none: ${String(error)}`);

    return [];
  }
}

export function publishReleases(
  releases: Release[],
  repositoryUrl: string,
): Promise<PublishedRelease[]> {
  return Promise.all(
    releases.map(async ({ notes, ...release }) => {
      const notesHtml = await renderReleaseNotes(notes, {
        idPrefix: `${release.tag}-`,
        repositoryUrl,
      });

      return { ...release, notesHtml };
    }),
  );
}
