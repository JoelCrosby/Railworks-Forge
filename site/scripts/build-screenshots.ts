import { mkdir, readdir, rm } from 'node:fs/promises';
import { join } from 'node:path';
import sharp from 'sharp';
import {
  outputFileName,
  outputWidths,
  type ScreenshotDefinition,
  type ScreenshotName,
  screenshotNames,
  screenshots,
  screenshotSourceDirectory,
} from '../src/lib/screenshots.ts';

const siteDirectory = join(import.meta.dirname, '..');
const sourceDirectory = join(siteDirectory, screenshotSourceDirectory);
const outputDirectory = join(siteDirectory, 'public', 'screenshots');

await Promise.all(screenshotNames.map(validateSource));
await mkdir(outputDirectory, { recursive: true });

const written = new Set<string>();

for (const name of screenshotNames) {
  for (const fileName of await writeScreenshot(name)) {
    written.add(fileName);
  }
}

await removeStaleFiles(written);

async function validateSource(name: ScreenshotName) {
  const definition: ScreenshotDefinition = screenshots[name];
  const sourcePath = join(sourceDirectory, definition.source);
  const metadata = await sharp(sourcePath)
    .metadata()
    .catch(() => {
      throw new Error(`${name}: cannot read ${sourcePath}`);
    });
  const { left, top, width, height } = definition.crop;
  const fitsSource = left + width <= metadata.width && top + height <= metadata.height;

  if (!fitsSource) {
    throw new Error(
      `${name}: crop ${width}x${height}+${left}+${top} exceeds the ${metadata.width}x${metadata.height} source`,
    );
  }
}

async function writeScreenshot(name: ScreenshotName): Promise<string[]> {
  const definition: ScreenshotDefinition = screenshots[name];
  const source = sharp(join(sourceDirectory, definition.source)).extract(definition.crop);
  const fileNames: string[] = [];

  for (const width of outputWidths(definition)) {
    const fileName = outputFileName(name, width);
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
