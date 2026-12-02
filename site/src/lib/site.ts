import type { LinkGroup, SiteLink } from './links';

const repositoryUrl = 'https://github.com/JoelCrosby/railworks-forge';

export const site = {
  name: 'Railworks Forge',
  description:
    'A free, open-source desktop application for managing Train Simulator (RailWorks) routes, scenarios, consists and assets on Windows and Linux.',
  url: 'https://railworksforge.com',
  repositoryUrl,
  disclaimer:
    'Not affiliated with Dovetail Games. Train Simulator and RailWorks are trademarks of Dovetail Games.',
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
