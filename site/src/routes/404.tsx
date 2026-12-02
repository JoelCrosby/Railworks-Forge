import { PageMeta } from '~/components/PageMeta';
import { Button, ButtonGroup, Container, PageHeading } from '~/components/ui';

// Prerendered with a 200 status so Nitro writes 404.html, which Cloudflare serves for unknown paths.
export default function NotFoundPage() {
  return (
    <>
      <PageMeta title="Page not found" noindex />
      <Container>
        <PageHeading
          eyebrow="404"
          title="Page not found"
          description="The page you requested does not exist. It may have been moved or removed."
        >
          <ButtonGroup>
            <Button href="/">Home</Button>
            <Button href="/download" variant="secondary">
              Download
            </Button>
          </ButtonGroup>
        </PageHeading>
      </Container>
    </>
  );
}
