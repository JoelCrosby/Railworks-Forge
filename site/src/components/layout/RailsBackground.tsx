export function RailsBackground() {
  return (
    <svg
      class="pointer-events-none absolute inset-0 size-full"
      viewBox="0 0 1200 760"
      preserveAspectRatio="xMaxYMin slice"
      aria-hidden="true"
    >
      <g fill="none" stroke-linecap="round">
        <path class="stroke-rail" stroke-width="1.2" d="M520 760 C 760 600, 900 420, 1240 120" />
        <path class="stroke-rail" stroke-width="1.2" d="M540 760 C 780 606, 918 430, 1250 134" />
        <path class="stroke-rail/80" d="M620 760 C 820 640, 980 470, 1260 260" />
        <path class="stroke-rail/80" d="M636 760 C 836 646, 994 478, 1266 274" />
        <path class="stroke-rail-faint" d="M430 760 C 720 560, 820 300, 1210 -10" />
        <path class="stroke-rail-faint" d="M446 760 C 736 566, 838 310, 1226 -2" />
        <path
          class="stroke-accent-soft [stroke-dasharray:40_1200] motion-safe:animate-rail-light motion-reduce:hidden"
          stroke-width="2"
          d="M520 760 C 760 600, 900 420, 1240 120"
        />
      </g>
    </svg>
  );
}
