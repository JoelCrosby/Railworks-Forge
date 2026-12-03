import type { LinkGroup, SiteLink } from './links';

export interface SearchLabels {
  dialogLabel: string;
  inputLabel: string;
  placeholder: string;
  idle: string;
  loading: string;
  empty: string;
  unavailable: string;
  results: string;
}

const siteUrl = 'https://railworksforge.com';
const repositoryUrl = 'https://github.com/JoelCrosby/Railworks-Forge';

export const site = {
  name: 'Railworks Forge',
  description:
    'A free, open-source Windows application for Train Simulator (RailWorks). It finds missing route assets and scenario vehicles, replaces vehicles in scenarios and replaces track across a route.',
  url: siteUrl,
  themeColor: '#18181b',
  lightThemeColor: '#f7f7f8',
  socialImage: {
    url: `${siteUrl}/og.jpg`,
    width: 1200,
    height: 630,
    alt: 'Railworks Forge, with its Routes page listing installed Train Simulator routes',
  },
  repositoryUrl,
  disclaimer:
    'Not affiliated with Dovetail Games. Train Simulator and RailWorks are trademarks of Dovetail Games.',
  search: {
    dialogLabel: 'Search the site',
    inputLabel: 'Search',
    placeholder: 'Search the documentation, downloads and changelog',
    idle: 'Type to search the documentation, downloads and changelog.',
    loading: 'Searching…',
    empty: 'No pages match this search.',
    unavailable: 'Search is unavailable at the moment. Try again shortly.',
    results: 'Search results',
  } satisfies SearchLabels,
  primaryAction: { label: 'Download', href: '/download' } satisfies SiteLink,
  navigation: [
    { label: 'Download', href: '/download' },
    { label: 'Docs', href: '/docs' },
    { label: 'Changelog', href: '/changelog' },
  ] satisfies SiteLink[],
  footer: [
    {
      title: 'Product',
      links: [
        { label: 'Download', href: '/download' },
        { label: 'Changelog', href: '/changelog' },
      ],
    },
    {
      title: 'Docs',
      links: [
        { label: 'Getting started', href: '/docs' },
        { label: 'Troubleshooting', href: '/docs/troubleshooting' },
      ],
    },
    {
      title: 'Project',
      links: [
        { label: 'Source code', href: repositoryUrl },
        { label: 'Report an issue', href: `${repositoryUrl}/issues` },
        { label: 'MIT licence', href: `${repositoryUrl}/blob/main/LICENSE` },
      ],
    },
  ] satisfies LinkGroup[],
};
