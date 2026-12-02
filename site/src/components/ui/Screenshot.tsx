import type { ImageSource } from '~/lib/content';

export interface ScreenshotProps extends ImageSource {
  priority?: boolean;
}

export function Screenshot(props: ScreenshotProps) {
  return (
    <figure class="overflow-hidden rounded-card border border-line bg-panel">
      <img
        class="block h-auto w-full"
        src={props.src}
        srcset={props.srcset}
        sizes={props.sizes ?? '100vw'}
        alt={props.alt}
        width={props.width}
        height={props.height}
        loading={props.priority ? 'eager' : 'lazy'}
        fetchpriority={props.priority ? 'high' : 'auto'}
        decoding="async"
      />
    </figure>
  );
}
