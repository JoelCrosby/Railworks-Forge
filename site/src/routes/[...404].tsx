import { HttpStatusCode } from '@solidjs/start';
import NotFoundPage from './404';

export default function CatchAllPage() {
  return (
    <>
      <HttpStatusCode code={404} />
      <NotFoundPage />
    </>
  );
}
