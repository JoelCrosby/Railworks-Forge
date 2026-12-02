import { useParams } from '@solidjs/router';
import { HttpStatusCode } from '@solidjs/start';
import { Show } from 'solid-js';
import { DocsPage } from '~/components/docs';
import { docGroups, findDocPage } from '~/lib/docs';
import NotFoundPage from '~/routes/404';

export default function DocsRoute() {
  const params = useParams();
  const page = () => findDocPage(params.slug ?? '');

  return (
    <Show when={page()} fallback={<MissingDocPage />} keyed>
      {(found) => <DocsPage page={found} groups={docGroups} />}
    </Show>
  );
}

function MissingDocPage() {
  return (
    <>
      <HttpStatusCode code={404} />
      <NotFoundPage />
    </>
  );
}
