// @refresh reload
import frauncesFont from '@fontsource-variable/fraunces/files/fraunces-latin-wght-normal.woff2?url';
import interFont from '@fontsource-variable/inter/files/inter-latin-wght-normal.woff2?url';
import { createHandler, type DocumentComponentProps, StartServer } from '@solidjs/start/server';
import { site } from '~/lib/site';

export default createHandler(() => <StartServer document={Document} />);

function Document(props: DocumentComponentProps) {
  return (
    <html lang="en-GB">
      <head>
        <meta charset="utf-8" />
        <meta name="viewport" content="width=device-width, initial-scale=1" />
        <meta name="theme-color" content={site.themeColor} />
        <link rel="icon" href="/icons/icon-32.png" type="image/png" sizes="32x32" />
        <link rel="icon" href="/favicon.svg" type="image/svg+xml" />
        <link rel="apple-touch-icon" href="/icons/apple-touch-icon.png" />
        <link rel="manifest" href="/site.webmanifest" />
        <link rel="preload" href={interFont} as="font" type="font/woff2" crossorigin="anonymous" />
        <link
          rel="preload"
          href={frauncesFont}
          as="font"
          type="font/woff2"
          crossorigin="anonymous"
        />
        {props.assets}
      </head>
      <body>
        <div id="app">{props.children}</div>
        {props.scripts}
      </body>
    </html>
  );
}
