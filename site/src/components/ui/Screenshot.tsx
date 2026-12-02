import type { ImageSource } from '~/lib/content';
import { ThemedImage } from './ThemedImage';

export interface ScreenshotProps {
  image: ImageSource;
  priority?: boolean;
}

export function Screenshot(props: ScreenshotProps) {
  return (
    <figure class="overflow-hidden rounded-card border border-line bg-panel">
      <ThemedImage class="block h-auto w-full" image={props.image} priority={props.priority} />
    </figure>
  );
}
