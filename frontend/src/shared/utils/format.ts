const numberFormat = new Intl.NumberFormat('ar-LY', { maximumFractionDigits: 2, minimumFractionDigits: 2 });

export function money(value: number | null | undefined, currency?: string | null): string {
  if (value === null || value === undefined) {
    return '—';
  }
  const formatted = numberFormat.format(value);
  return currency ? `${formatted} ${currency}` : formatted;
}

export function formatDate(value: string | null | undefined): string {
  if (!value) {
    return '—';
  }
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) {
    return '—';
  }
  return date.toLocaleDateString('ar-LY', { year: 'numeric', month: '2-digit', day: '2-digit' });
}

export function formatDateTime(value: string | null | undefined): string {
  if (!value) {
    return '—';
  }
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) {
    return '—';
  }
  return date.toLocaleString('ar-LY', { year: 'numeric', month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit' });
}

export function todayIso(): string {
  return new Date().toISOString().slice(0, 10);
}
