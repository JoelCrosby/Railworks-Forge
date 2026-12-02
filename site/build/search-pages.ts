import { readdir } from 'node:fs/promises';
import { join, relative, sep } from 'node:path';

export async function listHtmlFiles(directory: string): Promise<string[]> {
  const entries = await readdir(directory, { recursive: true, withFileTypes: true });

  return entries
    .filter((entry) => entry.isFile() && entry.name.endsWith('.html'))
    .map((entry) => relative(directory, join(entry.parentPath, entry.name)).split(sep).join('/'))
    .sort();
}

export function pageUrl(file: string): string {
  const path = file.replace(/\.html$/, '');

  return path === 'index' ? '/' : `/${path}`;
}
