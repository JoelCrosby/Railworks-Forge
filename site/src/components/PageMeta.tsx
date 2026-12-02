import { Link, Meta, Title } from '@solidjs/meta';
import { useLocation } from '@solidjs/router';
import { Show } from 'solid-js';
import { site } from '~/lib/site';

export interface PageMetaProps {
  title?: string;
  description?: string;
  noindex?: boolean;
}

export function PageMeta(props: PageMetaProps) {
  const location = useLocation();
  const title = () => (props.title ? `${props.title} · ${site.name}` : site.name);
  const description = () => props.description ?? site.description;
  const url = () => new URL(location.pathname, site.url).href;

  return (
    <>
      <Title>{title()}</Title>
      <Meta name="description" content={description()} />
      <Meta property="og:type" content="website" />
      <Meta property="og:site_name" content={site.name} />
      <Meta property="og:image" content={site.socialImage.url} />
      <Meta property="og:image:width" content={String(site.socialImage.width)} />
      <Meta property="og:image:height" content={String(site.socialImage.height)} />
      <Meta property="og:image:alt" content={site.socialImage.alt} />
      <Meta name="twitter:card" content="summary_large_image" />
      <Meta name="twitter:image:alt" content={site.socialImage.alt} />
      <Meta property="og:title" content={title()} />
      <Meta property="og:description" content={description()} />
      <Show when={props.noindex} fallback={<CanonicalLinks url={url()} />}>
        <Meta name="robots" content="noindex" />
      </Show>
    </>
  );
}

function CanonicalLinks(props: { url: string }) {
  return (
    <>
      <Link rel="canonical" href={props.url} />
      <Meta property="og:url" content={props.url} />
    </>
  );
}
