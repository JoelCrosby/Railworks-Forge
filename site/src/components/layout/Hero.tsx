import { children, type JSX, Show } from 'solid-js';
import { Container } from '~/components/ui';

export interface HeroProps {
  title: string;
  description: string;
  background?: JSX.Element;
  actions?: JSX.Element;
  media?: JSX.Element;
}

export function Hero(props: HeroProps) {
  const media = children(() => props.media);

  return (
    <section class="relative overflow-hidden pt-16">
      {props.background}
      <Container>
        <h1 class="max-w-[13ch] font-display text-display font-light">{props.title}</h1>
        <p class="mt-4 mb-6.5 max-w-[48ch] text-[16.5px] text-text-muted">{props.description}</p>
        {props.actions}
        <Show when={media()}>
          <div class="mt-12">{media()}</div>
        </Show>
      </Container>
    </section>
  );
}
