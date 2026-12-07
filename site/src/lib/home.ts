import type { Feature, FeatureSummary, ImageSource, SectionCopy } from './content';
import { screenshotImage } from './screenshots';

export const heroScreenshot: ImageSource = {
  ...screenshotImage('routes'),
  sizes: '(min-width: 1152px) 1072px, (min-width: 640px) calc(100vw - 80px), calc(100vw - 32px)',
};

export const mainFeatures: Feature[] = [
  {
    id: 'missing-assets',
    title: 'Missing assets and vehicles',
    icon: 'checks',
    tile: 'route',
    description:
      'Shows which assets a route needs, and which vehicles a scenario needs, that are not installed.',
    points: [
      'Lists each missing route blueprint with its provider and product.',
      'Separates products that are not installed from installed products with missing files.',
      'Marks each scenario service that has some or all of its vehicles missing.',
      'Exports route reports as CSV, JSON, Markdown or plain text.',
    ],
    links: [
      { label: 'Asset checks', href: '/docs/asset-checks' },
      { label: 'Scenarios and services', href: '/docs/scenarios' },
    ],
    images: [screenshotImage('checkAssets'), screenshotImage('scenario')],
  },
  {
    id: 'content-reports',
    title: 'Content reports',
    icon: 'package',
    tile: 'settings',
    description: 'Lists every product a route or scenario uses, and whether each one is installed.',
    points: [
      'Names the Steam DLC or Workshop item that includes each product, with its store page.',
      'Counts the products that are installed, partly installed and not installed.',
      'Covers the route scenery and track, its scenarios, or a single scenario.',
      'Exports as Markdown for forums, Steam and Discord, or as CSV, JSON or plain text.',
    ],
    links: [{ label: 'Content reports', href: '/docs/content-reports' }],
    images: [screenshotImage('contentReport')],
  },
  {
    id: 'vehicle-replacement',
    title: 'Vehicle replacement',
    icon: 'train',
    tile: 'consist',
    description: 'Replaces vehicles in a scenario with any installed vehicle.',
    points: [
      'Selects all the missing vehicles in a train, so they can be replaced together.',
      'Searches every installed vehicle by name, provider, product or blueprint.',
      'Replaces a whole train with a consist from the game.',
      'Backs up the scenario before saving.',
    ],
    links: [{ label: 'Editing trains', href: '/docs/editing-trains' }],
    images: [screenshotImage('trainEditor'), screenshotImage('vehicleLibrary')],
  },
  {
    id: 'track-replacement',
    title: 'Track replacement',
    icon: 'route',
    tile: 'scenario',
    description: 'Replaces the track used across a whole route.',
    points: [
      'Lists every track blueprint the route uses, with its number of sections.',
      'Marks track that is not installed and needs a replacement.',
      'Applies one replacement to matching tracks from other products.',
      "Backs up the route's track files before saving.",
    ],
    links: [{ label: 'Replacing track', href: '/docs/replacing-track' }],
    images: [screenshotImage('replaceTrack')],
  },
];

export const otherFeatures: FeatureSummary[] = [
  {
    title: 'Routes and scenarios',
    description: 'Lists installed routes and their scenarios, with completion from the game.',
    href: '/docs/routes',
  },
  {
    title: 'Train editing',
    description: 'Moves, flips, adds and deletes vehicles in a service.',
    href: '/docs/editing-trains',
  },
  {
    title: 'Package installation',
    description: 'Installs .rwp and .rpk packages.',
    href: '/docs/installing-packages',
  },
  {
    title: 'File conversion',
    description: 'Converts between .bin and .xml.',
    href: '/docs/converting-files',
  },
];

export const otherFeaturesSection: SectionCopy = {
  title: 'Other features',
};

export const closingSection = {
  title: 'Download',
  description: 'Railworks Forge is free and open source.',
};
