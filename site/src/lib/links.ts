export interface SiteLink {
  label: string;
  href: string;
}

export interface LinkGroup {
  title: string;
  links: SiteLink[];
}

const externalHrefPattern = /^([a-z][a-z\d+.-]*:|\/\/)/i;

export function isExternalHref(href: string): boolean {
  return externalHrefPattern.test(href);
}
