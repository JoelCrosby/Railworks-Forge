import type { ImageSource } from './content';

export interface Crop {
  left: number;
  top: number;
  width: number;
  height: number;
}

export interface ScreenshotDefinition {
  source: string;
  crop: Crop;
  alt: string;
}

export type ScreenshotTheme = 'dark' | 'light';

const screenshotThemes: ScreenshotTheme[] = ['dark', 'light'];

export const screenshotWidths = [640, 960, 1280, 1920, 2560];

const screenshotSourceDirectory = 'assets/screenshots';

export const screenshotDirectory = '/screenshots';

export const screenshots = {
  routes: {
    source: 'routes.webp',
    crop: { left: 0, top: 0, width: 2240, height: 1400 },
    alt: 'The Routes page of Railworks Forge, showing a grid of installed routes with their images',
  },
  checkAssets: {
    source: 'check-assets.webp',
    crop: { left: 0, top: 316, width: 1658, height: 1004 },
    alt: 'A route asset check listing missing blueprints, some not installed and some with a missing file',
  },
  scenario: {
    source: 'scenario.webp',
    crop: { left: 50, top: 418, width: 1350, height: 768 },
    alt: "A scenario's services, with those that have some or all of their vehicles missing highlighted",
  },
  trainEditor: {
    source: 'train-editor.webp',
    crop: { left: 50, top: 216, width: 1820, height: 890 },
    alt: 'A train with its two missing vehicles selected, ready to be replaced',
  },
  vehicleLibrary: {
    source: 'vehicle-library.webp',
    crop: { left: 1234, top: 218, width: 1116, height: 806 },
    alt: 'The vehicle library, with a search result chosen to replace the two selected vehicles',
  },
  contentReport: {
    source: 'content-report.webp',
    crop: { left: 0, top: 0, width: 2400, height: 1400 },
    alt: "A route's content report, with the products it uses counted by whether they are installed and a Markdown preview",
  },
  replaceTrack: {
    source: 'replace-track.webp',
    crop: { left: 762, top: 152, width: 1538, height: 1028 },
    alt: 'A route track with its replacement chosen from the track blueprints of another product',
  },
} satisfies Record<string, ScreenshotDefinition>;

export type ScreenshotName = keyof typeof screenshots;

const screenshotNames = Object.keys(screenshots) as ScreenshotName[];

export const screenshotCaptures = screenshotNames.flatMap((name) => {
  return screenshotThemes.map((theme) => ({ name, theme }));
});

export function outputWidths(definition: ScreenshotDefinition): number[] {
  const widths = screenshotWidths.map((width) => Math.min(width, definition.crop.width));

  return [...new Set(widths)];
}

export function outputHeight(definition: ScreenshotDefinition, width: number): number {
  return Math.round((definition.crop.height * width) / definition.crop.width);
}

export function sourcePath(definition: ScreenshotDefinition, theme: ScreenshotTheme): string {
  const directory =
    theme === 'light' ? `${screenshotSourceDirectory}/light` : screenshotSourceDirectory;

  return `${directory}/${definition.source}`;
}

export function outputFileName(
  name: ScreenshotName,
  theme: ScreenshotTheme,
  width: number,
): string {
  const suffix = theme === 'light' ? '-light' : '';

  return `${toKebabCase(name)}${suffix}-${width}.webp`;
}

export function screenshotImage(name: ScreenshotName): ImageSource {
  const definition: ScreenshotDefinition = screenshots[name];
  const widths = outputWidths(definition);
  const largest = widths[widths.length - 1];
  const fallback = widths.find((width) => width >= 1280) ?? largest;
  const url = (theme: ScreenshotTheme, width: number) => {
    return `${screenshotDirectory}/${outputFileName(name, theme, width)}`;
  };
  const srcset = (theme: ScreenshotTheme) => {
    return widths.map((width) => `${url(theme, width)} ${width}w`).join(', ');
  };

  return {
    src: url('dark', fallback),
    srcset: srcset('dark'),
    lightSrcset: srcset('light'),
    alt: definition.alt,
    width: largest,
    height: outputHeight(definition, largest),
  };
}

function toKebabCase(value: string): string {
  return value.replace(/[A-Z]/g, (letter) => `-${letter.toLowerCase()}`);
}
