import { describe, expect, it } from 'vitest';
import { renderReleaseNotes } from '../build/release-notes';
import { publishReleases } from '../build/releases-plugin';
import type { Release } from '../src/lib/releases/types';

const repositoryUrl = 'https://github.com/JoelCrosby/Railworks-Forge';
const render = (markdown: string) => {
  return renderReleaseNotes(markdown, { idPrefix: 'v1.0.0-', repositoryUrl });
};

describe('renderReleaseNotes', () => {
  it('renders Markdown lists and links', async () => {
    const html = await render('- Change a [route](https://example.com) image');

    expect(html).toBe(
      '<ul>\n<li>Change a <a href="https://example.com">route</a> image</li>\n</ul>',
    );
  });

  it('reads Windows line endings', async () => {
    expect(await render('## New\r\n\r\n- One\r\n- Two')).toBe(
      '<h3>New</h3>\n<ul>\n<li>One</li>\n<li>Two</li>\n</ul>',
    );
  });

  it('makes the highest heading in the notes an h3', async () => {
    const html = await render('## New\n\n### Routes\n\n## Fixed');

    expect(html).toBe('<h3>New</h3>\n<h4>Routes</h4>\n<h3>Fixed</h3>');
  });

  it('keeps deep headings at h6', async () => {
    expect(await render('# Summary\n\n###### Detail')).toBe('<h3>Summary</h3>\n<h6>Detail</h6>');
  });

  it('renders notes without headings', async () => {
    expect(await render('First release.')).toBe('<p>First release.</p>');
  });

  it('renders empty notes as an empty string', async () => {
    expect(await render('')).toBe('');
  });

  it('keeps safe raw HTML', async () => {
    const html = await render(
      '<details><summary>More</summary>\n\nHidden text\n\n</details>\n\nLine<br>two',
    );

    expect(html).toContain('<details><summary>More</summary>');
    expect(html).toContain('Line<br>two');
  });

  it('removes scripts, event handlers and script links', async () => {
    const html = await render(
      '<script>alert(1)</script>\n\n<img src="https://example.com/a.png" onerror="alert(1)">\n\n[x](javascript:alert(1))',
    );

    expect(html).toContain('<img src="https://example.com/a.png">');
    expect(html).not.toContain('script');
    expect(html).not.toContain('onerror');
  });

  it('prefixes footnote ids and the links to them', async () => {
    const html = await render('Text[^1]\n\n[^1]: Note');
    const hrefs = [...html.matchAll(/href="#([^"]+)"/g)].map((match) => match[1]);
    const ids = [...html.matchAll(/id="([^"]+)"/g)].map((match) => match[1]);

    expect(hrefs.length).toBeGreaterThan(0);
    expect(hrefs.every((href) => href.startsWith('v1.0.0-') && ids.includes(href))).toBe(true);
  });

  it('shortens links to pull requests and comparisons in the repository', async () => {
    const html = await render(
      `* Fix routes by @joel in ${repositoryUrl}/pull/12\n\n**Full Changelog**: ${repositoryUrl}/compare/v0.1.0...v0.2.0`,
    );

    expect(html).toContain(`<a href="${repositoryUrl}/pull/12">#12</a>`);
    expect(html).toContain(
      `<a href="${repositoryUrl}/compare/v0.1.0...v0.2.0">v0.1.0...v0.2.0</a>`,
    );
  });

  it('shortens repository links whatever their letter case', async () => {
    const html = await render('https://github.com/joelcrosby/railworks-forge/pull/7');

    expect(html).toContain('>#7</a>');
  });

  it('links mentions to GitHub profiles, but not inside code or email addresses', async () => {
    const html = await render('By @joel and @dependabot[bot]. Mail a@b.com. `@not`');

    expect(html).toContain('<a href="https://github.com/joel">@joel</a>');
    expect(html).toContain('<a href="https://github.com/apps/dependabot">@dependabot[bot]</a>');
    expect(html).toContain('a@b.com');
    expect(html).toContain('<code>@not</code>');
  });
});

describe('publishReleases', () => {
  const release: Release = {
    tag: 'v1.0.0',
    version: '1.0.0',
    name: 'v1.0.0',
    notes: '## New\n\n- One',
    publishedAt: '2026-12-01T00:00:00Z',
    url: `${repositoryUrl}/releases/tag/v1.0.0`,
    assets: [],
  };

  it('replaces the Markdown notes with rendered HTML', async () => {
    const [published] = await publishReleases([release], repositoryUrl);

    expect(published.notesHtml).toBe('<h3>New</h3>\n<ul>\n<li>One</li>\n</ul>');
    expect('notes' in published).toBe(false);
  });
});
