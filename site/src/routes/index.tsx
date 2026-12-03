import { ArrowRightIcon, DownloadIcon } from '~/components/icons';
import { Hero } from '~/components/layout';
import { PageMeta } from '~/components/PageMeta';
import {
  CallToAction,
  FeatureCards,
  FeatureLinks,
  FeatureSections,
  SectionHeader,
} from '~/components/sections';
import { Button, ButtonGroup, Container, Screenshot, Section } from '~/components/ui';
import {
  closingSection,
  heroScreenshot,
  mainFeatures,
  otherFeatures,
  otherFeaturesSection,
} from '~/lib/home';
import { site } from '~/lib/site';

export default function HomePage() {
  return (
    <>
      <PageMeta />
      <Hero
        title={site.name}
        description={site.description}
        actions={<DownloadActions />}
        media={
          <>
            <FeatureLinks label="Main features" features={mainFeatures} />
            <Screenshot image={heroScreenshot} priority />
          </>
        }
      />
      <Container>
        <FeatureSections features={mainFeatures} />
        <Section spacing="large" divided>
          <SectionHeader {...otherFeaturesSection} />
          <FeatureCards features={otherFeatures} />
        </Section>
        <Section spacing="large">
          <CallToAction {...closingSection} actions={<DownloadActions />} />
        </Section>
      </Container>
    </>
  );
}

function DownloadActions() {
  return (
    <ButtonGroup>
      <Button href="/download" leadingIcon={<DownloadIcon />}>
        Download
      </Button>
      <Button href="/docs" variant="secondary" trailingIcon={<ArrowRightIcon />}>
        Documentation
      </Button>
    </ButtonGroup>
  );
}
