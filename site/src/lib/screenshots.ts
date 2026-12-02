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

export const screenshotWidths = [640, 960, 1280, 1920, 2560];

export const screenshotSourceDirectory = 'assets/screenshots';

export const screenshotDirectory = '/screenshots';

export const screenshots = {
  routes: {
    source: 'routes.webp',
    crop: { left: 0, top: 0, width: 3360, height: 1960 },
    alt: 'The Routes page of Railworks Forge, showing a grid of installed routes with their images',
  },
  vehicleLibrary: {
    source: 'vehicle-library.webp',
    crop: { left: 0, top: 73, width: 3360, height: 994 },
    alt: 'A train being edited, with the vehicle library open to replace the selected vehicle',
  },
  routeDetail: {
    source: 'route-detail.webp',
    crop: { left: 0, top: 73, width: 1850, height: 974 },
    alt: "A route's scenarios with locomotive, type, duration and season",
  },
  scenario: {
    source: 'scenario.webp',
    crop: { left: 0, top: 73, width: 2800, height: 894 },
    alt: "A scenario's services with locomotive, length and blueprint",
  },
  consist: {
    source: 'consist.webp',
    crop: { left: 0, top: 73, width: 1850, height: 658 },
    alt: "A train's vehicles in order, with one vehicle selected",
  },
  checkAssets: {
    source: 'check-assets.webp',
    crop: { left: 0, top: 0, width: 1792, height: 1064 },
    alt: 'A route asset check listing two missing blueprints',
  },
} satisfies Record<string, ScreenshotDefinition>;

export type ScreenshotName = keyof typeof screenshots;

export const screenshotNames = Object.keys(screenshots) as ScreenshotName[];

export function outputWidths(definition: ScreenshotDefinition): number[] {
  const widths = screenshotWidths.map((width) => Math.min(width, definition.crop.width));

  return [...new Set(widths)];
}

export function outputHeight(definition: ScreenshotDefinition, width: number): number {
  return Math.round((definition.crop.height * width) / definition.crop.width);
}

export function outputFileName(name: ScreenshotName, width: number): string {
  return `${toKebabCase(name)}-${width}.webp`;
}

export function screenshotImage(name: ScreenshotName): ImageSource {
  const definition: ScreenshotDefinition = screenshots[name];
  const widths = outputWidths(definition);
  const largest = widths[widths.length - 1];
  const fallback = widths.find((width) => width >= 1280) ?? largest;
  const url = (width: number) => `${screenshotDirectory}/${outputFileName(name, width)}`;

  return {
    src: url(fallback),
    srcset: widths.map((width) => `${url(width)} ${width}w`).join(', '),
    alt: definition.alt,
    width: largest,
    height: outputHeight(definition, largest),
  };
}

function toKebabCase(value: string): string {
  return value.replace(/[A-Z]/g, (letter) => `-${letter.toLowerCase()}`);
}
