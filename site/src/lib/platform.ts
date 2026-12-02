import type { Platform } from '~/lib/releases/types';

export type DetectedPlatform = Platform | 'macos' | 'other';

export interface PlatformSignals {
  platformHint?: string;
  userAgent: string;
  maxTouchPoints?: number;
}

interface NavigatorWithUserAgentData extends Navigator {
  userAgentData?: { platform: string };
}

const mobilePattern = /android|iphone|ipad|ipod/;
const armPattern = /aarch64|arm64|armv\d/;
const chromeOsPattern = /cros|chrome os/;
const macPattern = /macos|macintosh|mac os x/;
const windowsPattern = /windows/;
const linuxPattern = /linux|x11/;

export function detectPlatform(signals: PlatformSignals): DetectedPlatform {
  const source = `${signals.platformHint ?? ''} ${signals.userAgent}`.toLowerCase();
  const isMobile = mobilePattern.test(source);
  const isChromeOs = chromeOsPattern.test(source);

  if (isMobile || isChromeOs) {
    return 'other';
  }

  const isMac = macPattern.test(source);
  // iPadOS Safari reports a desktop Mac user agent; only the touch support tells them apart.
  const isTouchMac = isMac && (signals.maxTouchPoints ?? 0) > 1;

  if (isTouchMac) {
    return 'other';
  }

  if (isMac) {
    return 'macos';
  }

  const isWindows = windowsPattern.test(source);

  if (isWindows) {
    return 'windows';
  }

  // Only x64 Linux builds exist, so ARM Linux falls back to the full list of builds.
  const isLinuxX64 = linuxPattern.test(source) && !armPattern.test(source);

  return isLinuxX64 ? 'linux' : 'other';
}

export function detectBrowserPlatform(): DetectedPlatform {
  const browser = navigator as NavigatorWithUserAgentData;

  return detectPlatform({
    platformHint: browser.userAgentData?.platform,
    userAgent: browser.userAgent,
    maxTouchPoints: browser.maxTouchPoints,
  });
}
