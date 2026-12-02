import { mkdir, readFile, writeFile } from 'node:fs/promises';
import { join } from 'node:path';
import sharp from 'sharp';
import { site } from '../src/lib/site.ts';

const siteDirectory = join(import.meta.dirname, '..');
const source = join(siteDirectory, 'public', 'favicon.svg');
const outputDirectory = join(siteDirectory, 'public', 'icons');

// The SVG tile sits 16 units inside a 256-unit canvas.
const tileInset = 16 / 256;

const icons = [
  { file: 'icon-32.png', size: 32, fullBleed: false },
  // iOS rounds the corners itself and shows transparent pixels as black, so this one is a full square.
  { file: 'apple-touch-icon.png', size: 180, fullBleed: true },
  { file: 'icon-192.png', size: 192, fullBleed: false },
  { file: 'icon-512.png', size: 512, fullBleed: false },
];

await mkdir(outputDirectory, { recursive: true });

for (const icon of icons) {
  const image = icon.fullBleed
    ? await fullBleedIcon(icon.size)
    : sharp(source, { density: 400 }).resize(icon.size, icon.size);

  await image.png({ compressionLevel: 9 }).toFile(join(outputDirectory, icon.file));
}

// Squaring the tile's corners keeps its gradient, so the crop has no flat-coloured wedges.
async function fullBleedIcon(size: number) {
  const svg = await readFile(source, 'utf8');
  const squareTile = Buffer.from(svg.replace('rx="52"', 'rx="0"'));
  const canvas = Math.round(size / (1 - 2 * tileInset));
  const inset = Math.round(canvas * tileInset);
  const rendered = await sharp(squareTile, { density: 400 })
    .resize(canvas, canvas)
    .png()
    .toBuffer();

  return sharp(rendered).extract({ left: inset, top: inset, width: size, height: size });
}

const manifest = {
  name: site.name,
  short_name: site.name,
  start_url: '/',
  display: 'browser',
  background_color: site.themeColor,
  theme_color: site.themeColor,
  icons: [
    { src: '/icons/icon-192.png', sizes: '192x192', type: 'image/png' },
    { src: '/icons/icon-512.png', sizes: '512x512', type: 'image/png' },
  ],
};

await writeFile(
  join(siteDirectory, 'public', 'site.webmanifest'),
  `${JSON.stringify(manifest, null, 2)}\n`,
);

console.log(`Wrote ${icons.length} icons and site.webmanifest`);
