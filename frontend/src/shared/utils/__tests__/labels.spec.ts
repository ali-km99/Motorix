import { describe, expect, it } from 'vitest';
import { docTypeLabel, docStatusLabel, DOC_TYPES, DOC_STATUS } from '../labels';
import { money, formatDate } from '../format';

describe('labels — تسميات العقود', () => {
  it('يغطي كل أنواع المستندات 1–14', () => {
    for (let type = 1; type <= 14; type++) {
      expect(DOC_TYPES[type], `نوع ${type}`).toBeTruthy();
    }
  });

  it('يغطي حالات المستند 0–3', () => {
    for (let status = 0; status <= 3; status++) {
      expect(DOC_STATUS[status], `حالة ${status}`).toBeTruthy();
    }
  });

  it('يعالج القيم الفارغة', () => {
    expect(docTypeLabel(null)).toBe('—');
    expect(docStatusLabel(undefined)).toBe('—');
    expect(docTypeLabel(99)).toBe('نوع 99');
  });
});

describe('format — العرض', () => {
  it('يعرض المبلغ بالعملة', () => {
    expect(money(1234.5, 'LYD')).toContain('LYD');
    expect(money(null)).toBe('—');
    expect(money(undefined)).toBe('—');
  });

  it('يعرض التاريخ أو شرطته', () => {
    expect(formatDate('2026-12-10')).not.toBe('—');
    expect(formatDate(null)).toBe('—');
    expect(formatDate('not-a-date')).toBe('—');
  });
});
