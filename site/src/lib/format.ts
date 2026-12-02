const megabyte = 1024 * 1024;

const sizeFormat = new Intl.NumberFormat('en-GB', { maximumFractionDigits: 1 });

const dateFormat = new Intl.DateTimeFormat('en-GB', {
  day: 'numeric',
  month: 'long',
  year: 'numeric',
  timeZone: 'UTC',
});

export function formatBytes(bytes: number): string {
  return `${sizeFormat.format(bytes / megabyte)} MB`;
}

export function formatDate(isoDate: string): string {
  return dateFormat.format(new Date(isoDate));
}
