import { join } from 'node:path';
import sharp from 'sharp';
import { describe, expect, it } from 'vitest';
import {
  outputFileName,
  outputHeight,
  outputWidths,
  type ScreenshotDefinition,
  screenshotImage,
  screenshots,
  screenshotCaptures,
  sourcePath,
} from '../src/lib/screenshots';

const siteDirectory = join(import.meta.dirname, '..');

function definitionWithWidth(width: number): ScreenshotDefinition {
  return { source: 'test.webp', alt: 'Test', crop: { left: 0, top: 0, width, height: 100 } };
}

describe('outputWidths', () => {
  it('stops at the full width of a narrow crop', () => {
    expect(outputWidths(screenshots.trainEditor)).toEqual([640, 960, 1280, 1820]);
  });

  it('caps a wide crop at the largest standard width', () => {
    expect(outputWidths(definitionWithWidth(3360))).toEqual([640, 960, 1280, 1920, 2560]);
  });

  it('does not repeat a crop that matches a standard width', () => {
    expect(outputWidths(definitionWithWidth(2560))).toEqual([640, 960, 1280, 1920, 2560]);
  });

  it('produces a single width for a crop narrower than the smallest width', () => {
    expect(outputWidths(definitionWithWidth(500))).toEqual([500]);
  });
});

describe('outputFileName', () => {
  it('uses the kebab-cased screenshot name', () => {
    expect(outputFileName('vehicleLibrary', 'dark', 640)).toBe('vehicle-library-640.webp');
  });

  it('marks the light capture', () => {
    expect(outputFileName('trainEditor', 'light', 640)).toBe('train-editor-light-640.webp');
  });
});

describe('screenshotImage', () => {
  it('describes the largest image and lists every width', () => {
    expect(screenshotImage('trainEditor')).toEqual({
      src: '/screenshots/train-editor-1280.webp',
      srcset:
        '/screenshots/train-editor-640.webp 640w, /screenshots/train-editor-960.webp 960w, /screenshots/train-editor-1280.webp 1280w, /screenshots/train-editor-1820.webp 1820w',
      lightSrcset:
        '/screenshots/train-editor-light-640.webp 640w, /screenshots/train-editor-light-960.webp 960w, /screenshots/train-editor-light-1280.webp 1280w, /screenshots/train-editor-light-1820.webp 1820w',
      alt: screenshots.trainEditor.alt,
      width: 1820,
      height: 890,
    });
  });
});

describe('outputHeight', () => {
  it('keeps the crop aspect ratio when the image is scaled down', () => {
    expect(outputHeight(definitionWithWidth(3360), 1680)).toBe(50);
  });
});

describe.each(screenshotCaptures)('$name in $theme', ({ name, theme }) => {
  const definition: ScreenshotDefinition = screenshots[name];

  it('crops within its source image', async () => {
    const source = join(siteDirectory, sourcePath(definition, theme));
    const { width = 0, height = 0 } = await sharp(source).metadata();
    const { left, top, width: cropWidth, height: cropHeight } = definition.crop;

    expect(left + cropWidth).toBeLessThanOrEqual(width);
    expect(top + cropHeight).toBeLessThanOrEqual(height);
  });

  it('has generated files with the expected dimensions', async () => {
    const dimensions = await Promise.all(
      outputWidths(definition).map(async (width) => {
        const file = join(
          siteDirectory,
          'public',
          'screenshots',
          outputFileName(name, theme, width),
        );
        const metadata = await sharp(file).metadata();

        return [metadata.width, metadata.height];
      }),
    );
    const expected = outputWidths(definition).map((width) => {
      return [width, outputHeight(definition, width)];
    });

    expect(dimensions).toEqual(expected);
  });
});
