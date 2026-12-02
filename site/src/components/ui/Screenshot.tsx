export interface ScreenshotProps {
  src: string;
  alt: string;
  width: number;
  height: number;
}

export function Screenshot(props: ScreenshotProps) {
  return (
    <figure class="overflow-hidden rounded-t-frame border border-b-0 border-line-strong bg-panel shadow-glow">
      <img
        class="block h-auto w-full"
        src={props.src}
        alt={props.alt}
        width={props.width}
        height={props.height}
        decoding="async"
      />
    </figure>
  );
}
