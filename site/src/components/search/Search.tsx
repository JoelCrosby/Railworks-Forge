import { useNavigate } from '@solidjs/router';
import { createSignal, onCleanup, onMount } from 'solid-js';
import { isApplePlatform, isSearchShortcut, type SearchFunction } from '~/lib/search';
import type { SearchLabels } from '~/lib/site';
import { SearchButton } from './SearchButton';
import { SearchDialog } from './SearchDialog';

export interface SearchProps {
  labels: SearchLabels;
  search: SearchFunction;
}

interface NavigatorWithUserAgentData extends Navigator {
  userAgentData?: { platform: string };
}

export function Search(props: SearchProps) {
  const navigate = useNavigate();
  const [open, setOpen] = createSignal(false);
  const [applePlatform, setApplePlatform] = createSignal(false);

  onMount(() => {
    const browser = navigator as NavigatorWithUserAgentData;
    const isApple = isApplePlatform(browser.userAgentData?.platform ?? browser.platform);

    setApplePlatform(isApple);

    const onKeyDown = (event: KeyboardEvent) => {
      const isShortcut = !event.repeat && isSearchShortcut(event, isApple);

      if (isShortcut) {
        event.preventDefault();
        setOpen(true);
      }
    };

    document.addEventListener('keydown', onKeyDown);
    onCleanup(() => document.removeEventListener('keydown', onKeyDown));
  });

  return (
    <>
      <SearchButton
        label={props.labels.inputLabel}
        shortcut={applePlatform() ? '⌘ K' : 'Ctrl K'}
        keyShortcuts={applePlatform() ? 'Meta+K' : 'Control+K'}
        onOpen={() => setOpen(true)}
      />
      <SearchDialog
        open={open()}
        labels={props.labels}
        search={props.search}
        onNavigate={(url) => navigate(url)}
        onClose={() => setOpen(false)}
      />
    </>
  );
}
