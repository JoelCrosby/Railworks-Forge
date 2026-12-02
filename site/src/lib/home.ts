import type { Feature, ImageSource, Question, SectionCopy, Step } from './content';

export const heroScreenshot: ImageSource = {
  src: '/screenshots/routes.webp',
  alt: 'The Routes page of Railworks Forge, showing a grid of installed routes with their images',
  width: 2000,
  height: 1167,
};

export const features: Feature[] = [
  {
    title: 'Consists and the vehicle library',
    description:
      'Replaces, inserts or adds vehicles from an index of every installed vehicle. The index can be searched by name, provider, product or blueprint.',
    size: 'wide',
    image: {
      src: '/screenshots/vehicle-library.webp',
      alt: 'A train being edited, with the vehicle library open to replace the selected vehicle',
      width: 1800,
      height: 536,
    },
  },
  {
    title: 'Routes and scenarios',
    description:
      "Lists each route's scenarios with locomotive, type, duration, season and completion.",
    size: 'narrow',
    image: {
      src: '/screenshots/route-detail.webp',
      alt: "A route's scenarios with locomotive, type, duration and season",
      width: 1100,
      height: 583,
    },
  },
  {
    title: 'Scenario services',
    description: 'Lists every service in a scenario with its locomotive, length and blueprint.',
    size: 'narrow',
    image: {
      src: '/screenshots/scenario.webp',
      alt: "A scenario's services with locomotive, length and blueprint",
      width: 1100,
      height: 450,
    },
  },
  {
    title: 'Train editing',
    description: 'Moves, flips, replaces or deletes vehicles in a service.',
    size: 'narrow',
    image: {
      src: '/screenshots/consist.webp',
      alt: "A train's vehicles in order, with one vehicle selected",
      width: 1100,
      height: 381,
    },
  },
  {
    title: 'Asset checks',
    description: 'Checks a route for missing blueprints and reports which products they belong to.',
    size: 'narrow',
    image: {
      src: '/screenshots/check-assets.webp',
      alt: 'A route asset check listing two missing blueprints',
      width: 1100,
      height: 653,
    },
  },
];

export const additionalFeatures: string[] = [
  'Installs .rwp and .rpk packages',
  'Converts between .bin and .xml',
  'Replaces track blueprints across a route',
  'Saves consists as presets',
];

export const installationSteps: Step[] = [
  {
    title: 'Download and extract',
    description:
      'Download the zip archive for Windows or the tar archive for Linux and extract it to any folder.',
  },
  {
    title: 'Select the RailWorks folder',
    description:
      'On Windows, the Train Simulator installation is normally found automatically. On Linux, select the folder that contains Assets and Content in Settings, then restart the application.',
  },
  {
    title: 'Open a route',
    description:
      'Routes and scenarios are read from the installation and listed on the Routes page.',
  },
];

export const questions: Question[] = [
  {
    question: 'Does it work with Train Simulator running under Steam Proton?',
    answer:
      "Yes. Use the Linux build and select the RailWorks folder in the Steam library. Saving edits runs Train Simulator's serz64.exe, which requires Wine on Linux.",
  },
  {
    question: 'Are changes to scenarios reversible?',
    answer:
      "Scenario and track files are backed up before the application saves an edit to them. The backups folder can be opened from the More menu on a scenario's page.",
  },
  {
    question: 'Is there a macOS version?',
    answer: 'No. Builds are provided for Windows and Linux only.',
  },
  {
    question: 'What is the licence?',
    answer: 'Railworks Forge is free and open source under the MIT licence.',
  },
];

export const featuresSection: SectionCopy = {
  title: 'Features',
  lead: 'Railworks Forge reads the RailWorks installation directly. Scenario and track files are backed up before the application saves an edit to them.',
};

export const installationSection: SectionCopy = {
  title: 'Installation',
  lead: 'There is no installer. The application runs from the extracted archive.',
};

export const questionsSection: SectionCopy = {
  label: 'FAQ',
  title: 'Frequently asked questions',
};

export const closingSection = {
  title: 'Download',
  description: 'Railworks Forge is free and open source, with builds for Windows and Linux.',
};
