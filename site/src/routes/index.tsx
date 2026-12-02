import { ArrowRightIcon, DownloadIcon } from '~/components/icons';
import { Hero, RailsBackground } from '~/components/layout';
import { PageMeta } from '~/components/PageMeta';
import { Button, ButtonGroup, Screenshot } from '~/components/ui';
import { site } from '~/lib/site';

export default function HomePage() {
  return (
    <>
      <PageMeta />
      <Hero
        title={site.name}
        description={site.description}
        background={<RailsBackground />}
        actions={
          <ButtonGroup>
            <Button href="/download" leadingIcon={<DownloadIcon />}>
              Download
            </Button>
            <Button href="/docs" variant="secondary" trailingIcon={<ArrowRightIcon />}>
              Documentation
            </Button>
          </ButtonGroup>
        }
        media={
          <Screenshot
            src="/screenshots/routes.webp"
            alt="The Routes page of Railworks Forge, showing a grid of installed routes with their images"
            width={2000}
            height={1167}
          />
        }
      />
    </>
  );
}
