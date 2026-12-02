import { MetaProvider } from '@solidjs/meta';
import { Router, type RouteSectionProps } from '@solidjs/router';
import { FileRoutes } from '@solidjs/start/router';
import { Suspense } from 'solid-js';
import { RootLayout } from '~/components/layout';
import './app.css';

export default function App() {
  return (
    <Router root={Root}>
      <FileRoutes />
    </Router>
  );
}

function Root(props: RouteSectionProps) {
  return (
    <MetaProvider>
      <RootLayout>
        <Suspense>{props.children}</Suspense>
      </RootLayout>
    </MetaProvider>
  );
}
