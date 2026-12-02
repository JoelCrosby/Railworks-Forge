import { Show } from 'solid-js';
import type { ImageSource } from '~/lib/content';

export interface ThemedImageProps {
  image: ImageSource;
  class?: string;
  sizes?: string;
  priority?: boolean;
}

export function ThemedImage(props: ThemedImageProps) {
  const sizes = () => props.sizes ?? props.image.sizes ?? '100vw';

  return (
    <picture class="contents">
      <Show when={props.image.lightSrcset}>
        {(lightSrcset) => {
          return (
            <source media="(prefers-color-scheme: light)" srcset={lightSrcset()} sizes={sizes()} />
          );
        }}
      </Show>
      <img
        class={props.class}
        src={props.image.src}
        srcset={props.image.srcset}
        sizes={sizes()}
        alt={props.image.alt}
        width={props.image.width}
        height={props.image.height}
        loading={props.priority ? 'eager' : 'lazy'}
        fetchpriority={props.priority ? 'high' : 'auto'}
        decoding="async"
      />
    </picture>
  );
}
