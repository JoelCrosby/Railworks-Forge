import { readFile } from 'node:fs/promises';
import { join } from 'node:path';
import { existsSync } from 'node:fs';
import { chromium } from 'playwright-core';
import { site } from '../src/lib/site.ts';

const siteDirectory = join(import.meta.dirname, '..');
const fontDirectory = join(siteDirectory, 'node_modules', '@fontsource-variable');
const output = join(siteDirectory, 'public', 'og.jpg');
const browserPath = process.env.CHROMIUM_PATH ?? '/usr/bin/chromium';
const { width, height } = site.socialImage;

if (!existsSync(browserPath)) {
  throw new Error(
    `Chromium was not found at ${browserPath}. Set CHROMIUM_PATH to a Chromium or Chrome executable.`,
  );
}

const dataUri = async (path: string, type: string) => {
  return `data:${type};base64,${(await readFile(path)).toString('base64')}`;
};

const fraunces = await dataUri(
  join(fontDirectory, 'fraunces', 'files', 'fraunces-latin-wght-normal.woff2'),
  'font/woff2',
);
const inter = await dataUri(
  join(fontDirectory, 'inter', 'files', 'inter-latin-wght-normal.woff2'),
  'font/woff2',
);
const logo = await dataUri(join(siteDirectory, 'public', 'favicon.svg'), 'image/svg+xml');
const screenshot = await dataUri(
  join(siteDirectory, 'public', 'screenshots', 'routes-1280.webp'),
  'image/webp',
);

const html = `<!doctype html>
<html>
<head>
<style>
  @font-face { font-family: Fraunces; src: url(${fraunces}) format('woff2'); font-weight: 100 900; }
  @font-face { font-family: Inter; src: url(${inter}) format('woff2'); font-weight: 100 900; }
  * { margin: 0; box-sizing: border-box; }
  body { width: ${width}px; height: ${height}px; background: ${site.themeColor}; color: #f2f4f7; font-family: Inter; overflow: hidden; position: relative; }
  .rails { position: absolute; inset: 0; }
  .text { position: absolute; left: 72px; top: 76px; width: 520px; }
  .logo { width: 64px; height: 64px; display: block; }
  h1 { font-family: Fraunces; font-weight: 300; font-size: 80px; line-height: 1.02; letter-spacing: -0.035em; margin-top: 56px; }
  p { margin-top: 28px; font-size: 24px; line-height: 1.45; color: #9aa2af; }
  .shot { position: absolute; left: 640px; top: 120px; width: 760px; border: 1px solid #2a2f38; border-radius: 12px; overflow: hidden; box-shadow: 0 0 120px -20px rgb(76 141 255 / 0.35); }
  .shot img { display: block; width: 100%; }
</style>
</head>
<body>
 <svg class="rails" viewBox="0 0 ${width} ${height}" fill="none" stroke-linecap="round">
    <path stroke="#1c3a72" stroke-width="1.5" d="M380 630 C 620 500, 760 300, 1240 60" />
    <path stroke="#1c3a72" stroke-width="1.5" d="M402 630 C 642 506, 780 310, 1250 76" />
    <path stroke="#132848" stroke-width="1.2" d="M240 630 C 560 440, 700 180, 1180 -20" />
    <path stroke="#132848" stroke-width="1.2" d="M260 630 C 580 446, 720 190, 1196 -10" />
  </svg>
  <div class="text">
    <img class="logo" src="${logo}" alt="">
    <h1>${site.name}</h1>
    <p>${site.description}</p>
  </div>
  <div class="shot"><img src="${screenshot}" alt=""></div>
</body>
</html>`;

const browser = await chromium.launch({ executablePath: browserPath });

try {
  const page = await browser.newPage({ viewport: { width, height } });

  await page.setContent(html, { waitUntil: 'load' });
  await page.evaluate(() => document.fonts.ready);
  await page.screenshot({ path: output, type: 'jpeg', quality: 86 });
  console.log(`Wrote ${output}`);
} finally {
  await browser.close();
}
