import type { Feature, ImageSource, Question, SectionCopy, Step } from './content';
import { screenshotImage } from './screenshots';

export const heroScreenshot: ImageSource = {
  ...screenshotImage('routes'),
  sizes: '(min-width: 1152px) 1072px, (min-width: 640px) calc(100vw - 80px), calc(100vw - 32px)',
};

export const features: Feature[] = [
  {
    title: 'Consists and the vehicle library',
    icon: 'train',
    tile: 'consist',
    description:
      'Replaces, inserts or adds vehicles from an index of every installed vehicle. The index can be searched by name, provider, product or blueprint.',
    size: 'wide',
    image: screenshotImage('vehicleLibrary'),
  },
  {
    title: 'Routes and scenarios',
    icon: 'route',
    tile: 'route',
    description:
      "Lists each route's scenarios with locomotive, type, duration, season and completion.",
    size: 'narrow',
    image: screenshotImage('routeDetail'),
  },
  {
    title: 'Scenario services',
    icon: 'scenario',
    tile: 'scenario',
    description: 'Lists every service in a scenario with its locomotive, length and blueprint.',
    size: 'narrow',
    image: screenshotImage('scenario'),
  },
  {
    title: 'Train editing',
    icon: 'train',
    tile: 'consist',
    description: 'Moves, flips, replaces or deletes vehicles in a service.',
    size: 'narrow',
    image: screenshotImage('consist'),
  },
  {
    title: 'Asset checks',
    icon: 'checks',
    tile: 'route',
    description: 'Checks a route for missing blueprints and reports which products they belong to.',
    size: 'narrow',
    image: screenshotImage('checkAssets'),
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
