import type { Component } from 'solid-js';

export interface DocHeading {
  id: string;
  text: string;
}

export interface DocPage {
  slug: string;
  title: string;
  description: string;
}

export interface DocGroup {
  title: string;
  pages: DocPage[];
}

export interface DocModule {
  default: Component;
  headings: DocHeading[];
}

export interface DocNeighbours {
  previous?: DocPage;
  next?: DocPage;
}

export const docGroups: DocGroup[] = [
  {
    title: 'Getting started',
    pages: [
      {
        slug: '',
        title: 'Introduction',
        description: 'What Railworks Forge does and what it needs to run.',
      },
      {
        slug: 'first-run',
        title: 'First run',
        description: 'Select the RailWorks folder so Railworks Forge can read the installation.',
      },
    ],
  },
  {
    title: 'Using Railworks Forge',
    pages: [
      {
        slug: 'routes',
        title: 'Routes',
        description: 'Browse, search, filter and sort the installed routes.',
      },
      {
        slug: 'route-page',
        title: 'Route page',
        description: "View a route's scenarios with their completion, and change route details.",
      },
      {
        slug: 'asset-checks',
        title: 'Asset checks',
        description:
          'Find the blueprints a route uses that are not installed, and export a report.',
      },
      {
        slug: 'content-reports',
        title: 'Content reports',
        description:
          'List the products a route or scenario uses, whether each is installed and where it comes from.',
      },
      {
        slug: 'scenarios',
        title: 'Scenarios and services',
        description:
          'View the services in a scenario, check their assets and delete or replace them.',
      },
      {
        slug: 'editing-trains',
        title: 'Editing trains',
        description: 'Move, flip, replace, add and delete vehicles, and save the scenario.',
      },
      {
        slug: 'replacing-track',
        title: 'Replacing track',
        description: 'Replace track blueprints across a route.',
      },
      {
        slug: 'installing-packages',
        title: 'Installing packages',
        description: 'Install .rwp and .rpk packages into the RailWorks folder.',
      },
      {
        slug: 'converting-files',
        title: 'Converting files',
        description: 'Convert RailWorks .bin files to .xml and back.',
      },
    ],
  },
  {
    title: 'Reference',
    pages: [
      {
        slug: 'settings',
        title: 'Settings',
        description: 'Every option on the Settings page.',
      },
      {
        slug: 'backups',
        title: 'Backups',
        description: 'What is backed up, when, where backups are stored and how to restore them.',
      },
      {
        slug: 'file-locations',
        title: 'File locations',
        description: 'Where Railworks Forge keeps its settings, logs, backups and caches.',
      },
      {
        slug: 'troubleshooting',
        title: 'Troubleshooting',
        description: 'Common messages and problems, and what to do about them.',
      },
    ],
  },
];

export const docPages: DocPage[] = docGroups.flatMap((group) => group.pages);

const docModules = import.meta.glob<DocModule>('../content/docs/*.mdx');

export function docHref(page: DocPage): string {
  return page.slug ? `/docs/${page.slug}` : '/docs';
}

export function findDocPage(slug: string): DocPage | undefined {
  return docPages.find((page) => page.slug === slug);
}

export function findDocGroup(page: DocPage): DocGroup | undefined {
  return docGroups.find((group) => group.pages.includes(page));
}

export function findNeighbours(page: DocPage): DocNeighbours {
  const index = docPages.indexOf(page);

  return { previous: docPages[index - 1], next: docPages[index + 1] };
}

export async function loadDoc(page: DocPage): Promise<DocModule> {
  const fileName = page.slug || 'index';
  const load = docModules[`../content/docs/${fileName}.mdx`];

  if (!load) {
    throw new Error(`No content file for the docs page "${page.title}" (${fileName}.mdx)`);
  }

  return load();
}
