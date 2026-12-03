import { children, type JSX, Show } from 'solid-js';
import { Container } from '~/components/ui';

export interface HeroProps {
  title: string;
  description: string;
  actions?: JSX.Element;
  media?: JSX.Element;
}

export function Hero(props: HeroProps) {
  const media = children(() => props.media);

  return (
    <section class="pt-16 pb-14">
      <Container>
        <h1 class="text-display font-bold">{props.title}</h1>
        <p class="mt-4 mb-6 max-w-[54ch] text-[17px] text-text-muted">{props.description}</p>
        {props.actions}
        <Show when={media()}>
          <div class="mt-12">{media()}</div>
        </Show>
      </Container>
    </section>
  );
}
