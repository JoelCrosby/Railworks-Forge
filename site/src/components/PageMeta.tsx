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
