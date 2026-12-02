// @refresh reload
import { createHandler, type DocumentComponentProps, StartServer } from '@solidjs/start/server';

export default createHandler(() => <StartServer document={Document} />);

function Document(props: DocumentComponentProps) {
  return (
    <html lang="en-GB">
      <head>
        <meta charset="utf-8" />
        <meta name="viewport" content="width=device-width, initial-scale=1" />
        <meta name="theme-color" content="#08090b" />
        <link rel="icon" href="/favicon.svg" type="image/svg+xml" />
        {props.assets}
      </head>
      <body>
        <div id="app">{props.children}</div>
        {props.scripts}
      </body>
    </html>
  );
}
