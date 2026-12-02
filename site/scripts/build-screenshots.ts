import { mkdir, readdir, rm } from 'node:fs/promises';
import { join } from 'node:path';
import sharp from 'sharp';
import {
  outputFileName,
  outputWidths,
  type ScreenshotDefinition,
  type ScreenshotName,
  screenshots,
  type ScreenshotTheme,
  screenshotCaptures,
  sourcePath,
} from '../src/lib/screenshots.ts';

const siteDirectory = join(import.meta.dirname, '..');
const outputDirectory = join(siteDirectory, 'public', 'screenshots');

await Promise.all(screenshotCaptures.map(({ name, theme }) => validateSource(name, theme)));
await mkdir(outputDirectory, { recursive: true });

const written = new Set<string>();

for (const { name, theme } of screenshotCaptures) {
  for (const fileName of await writeScreenshot(name, theme)) {
    written.add(fileName);
  }
}

await removeStaleFiles(written);

async function validateSource(name: ScreenshotName, theme: ScreenshotTheme) {
  const definition: ScreenshotDefinition = screenshots[name];
  const path = join(siteDirectory, sourcePath(definition, theme));
  const metadata = await sharp(path)
    .metadata()
    .catch(() => {
      throw new Error(`${name}: cannot read ${path}`);
    });
  const { left, top, width, height } = definition.crop;
  const fitsSource = left + width <= metadata.width && top + height <= metadata.height;

  if (!fitsSource) {
    throw new Error(
      `${path}: crop ${width}x${height}+${left}+${top} exceeds the ${metadata.width}x${metadata.height} source`,
    );
  }
}

async function writeScreenshot(name: ScreenshotName, theme: ScreenshotTheme): Promise<string[]> {
  const definition: ScreenshotDefinition = screenshots[name];
  const source = sharp(join(siteDirectory, sourcePath(definition, theme))).extract(definition.crop);
  const fileNames: string[] = [];

  for (const width of outputWidths(definition)) {
    const fileName = outputFileName(name, theme, width);
    const info = await source
      .clone()
      .resize({ width })
      .webp({ quality: 82, smartSubsample: true, effort: 6 })
      .toFile(join(outputDirectory, fileName));

    fileNames.push(fileName);
    console.log(`${fileName}  ${info.width}x${info.height}  ${Math.round(info.size / 1024)} KB`);
  }

  return fileNames;
}

async function removeStaleFiles(written: Set<string>) {
  const files = await readdir(outputDirectory);
  const stale = files.filter((file) => file.endsWith('.webp') && !written.has(file));

  await Promise.all(stale.map((file) => rm(join(outputDirectory, file))));
}
