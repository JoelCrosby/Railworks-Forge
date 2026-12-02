export interface RichTextProps {
  html: string;
}

const descendantStyles = [
  '[&_h2]:mt-6 [&_h2]:mb-2 [&_h2]:text-base [&_h2]:font-semibold [&_h2]:text-text',
  '[&_h3]:mt-5 [&_h3]:mb-2 [&_h3]:font-mono [&_h3]:text-xs [&_h3]:font-medium [&_h3]:tracking-wide [&_h3]:text-text-faint [&_h3]:uppercase',
  '[&_h4]:mt-4 [&_h4]:mb-1.5 [&_h4]:text-[13.5px] [&_h4]:font-medium [&_h4]:text-text',
  '[&_h5]:mt-3 [&_h5]:mb-1 [&_h5]:font-medium [&_h5]:text-text',
  '[&_h6]:mt-3 [&_h6]:mb-1 [&_h6]:font-medium [&_h6]:text-text-muted',
  '[&_p]:my-2.5',
  '[&_ul]:my-2.5 [&_ul]:list-disc [&_ul]:space-y-1.5 [&_ul]:pl-5',
  '[&_ol]:my-2.5 [&_ol]:list-decimal [&_ol]:space-y-1.5 [&_ol]:pl-5',
  '[&_.task-list-item]:list-none [&_.task-list-item_input]:mr-2',
  '[&_a]:text-accent-soft [&_a]:underline [&_a]:decoration-accent-soft/40 [&_a]:underline-offset-2',
  '[&_strong]:font-medium [&_strong]:text-text',
  '[&_del]:text-text-faint',
  '[&_code]:rounded-tag [&_code]:border [&_code]:border-line [&_code]:bg-panel-raised [&_code]:px-1 [&_code]:font-mono [&_code]:text-[0.85em] [&_code]:text-accent-soft',
  '[&_pre]:my-3 [&_pre]:overflow-x-auto [&_pre]:rounded-card [&_pre]:border [&_pre]:border-line [&_pre]:bg-panel [&_pre]:p-3',
  '[&_pre_code]:border-0 [&_pre_code]:bg-transparent [&_pre_code]:p-0 [&_pre_code]:text-text-muted',
  '[&_blockquote]:my-3 [&_blockquote]:border-l-2 [&_blockquote]:border-line-strong [&_blockquote]:pl-3.5',
  '[&_table]:my-3 [&_table]:block [&_table]:overflow-x-auto [&_table]:border-collapse',
  '[&_th]:border [&_th]:border-line [&_th]:px-2.5 [&_th]:py-1.5 [&_th]:text-left [&_th]:font-medium [&_th]:text-text',
  '[&_td]:border [&_td]:border-line [&_td]:px-2.5 [&_td]:py-1.5',
  '[&_hr]:my-5 [&_hr]:border-line',
  '[&_img]:my-3 [&_img]:h-auto [&_img]:max-w-full [&_img]:rounded-card [&_img]:border [&_img]:border-line',
  '[&_details]:my-3 [&_summary]:cursor-pointer [&_summary]:text-text',
  '[&_.footnotes]:mt-6 [&_.footnotes]:border-t [&_.footnotes]:border-line [&_.footnotes]:pt-3 [&_.footnotes]:text-[13px]',
  '[&>:first-child]:mt-0',
].join(' ');

export function RichText(props: RichTextProps) {
  return (
    <div
      class={`text-[14px] leading-relaxed [overflow-wrap:anywhere] text-text-muted ${descendantStyles}`}
      innerHTML={props.html}
    />
  );
}
