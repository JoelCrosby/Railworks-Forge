import { ArrowRightIcon, DownloadIcon } from '~/components/icons';
import { Hero, RailsBackground } from '~/components/layout';
import { PageMeta } from '~/components/PageMeta';
import {
  CallToAction,
  FeatureGrid,
  InlineList,
  QuestionList,
  SectionHeader,
  SplitLayout,
  StepList,
} from '~/components/sections';
import { Button, ButtonGroup, Container, Screenshot, Section } from '~/components/ui';
import {
  additionalFeatures,
  closingSection,
  features,
  featuresSection,
  heroScreenshot,
  installationSection,
  installationSteps,
  questions,
  questionsSection,
} from '~/lib/home';
import { site } from '~/lib/site';

export default function HomePage() {
  return (
    <>
      <PageMeta />
      <Hero
        title={site.name}
        description={site.description}
        background={<RailsBackground />}
        actions={<DownloadActions />}
        media={<Screenshot {...heroScreenshot} priority />}
      />
      <Container>
        <Section spacing="large" divided>
          <SectionHeader {...featuresSection} />
          <FeatureGrid features={features} />
          <InlineList label="Additional features" items={additionalFeatures} />
        </Section>
        <Section spacing="large">
          <SectionHeader {...installationSection} />
          <StepList steps={installationSteps} />
        </Section>
        <Section spacing="large">
          <SplitLayout aside={<SectionHeader {...questionsSection} flush />}>
            <QuestionList questions={questions} />
          </SplitLayout>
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
