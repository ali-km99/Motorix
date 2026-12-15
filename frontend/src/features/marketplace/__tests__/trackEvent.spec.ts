import { beforeEach, describe, expect, it, vi } from 'vitest';

vi.mock('../../../core/api/client', () => ({
  apiPost: vi.fn(() => Promise.resolve({})),
}));

import { apiPost } from '../../../core/api/client';
import { EVENT_CONTACT, EVENT_VIEW, EVENT_WHATSAPP, trackEvent, whatsappLink } from '../trackEvent';

describe('trackEvent — تتبع أحداث السوق', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it('يرسل الحدث إلى نقطة الأحداث الصحيحة', () => {
    trackEvent('kia-cerato-2021', EVENT_VIEW);
    expect(apiPost).toHaveBeenCalledWith('/api/v1/marketplace/cars/kia-cerato-2021/events', { eventType: 0 });
  });

  it('لا يرمي عند فشل التتبع (تجربة المستخدم أولاً)', async () => {
    vi.mocked(apiPost).mockRejectedValueOnce(new Error('network'));
    expect(() => trackEvent('x', EVENT_CONTACT)).not.toThrow();
    await Promise.resolve();
  });

  it('قيم الأحداث ثابتة 0/1/2', () => {
    expect(EVENT_VIEW).toBe(0);
    expect(EVENT_CONTACT).toBe(1);
    expect(EVENT_WHATSAPP).toBe(2);
  });
});

describe('whatsappLink — تطبيع أرقام الهواتف', () => {
  it('يزيل الصفر الleading ويضيف رمز الدولة', () => {
    expect(whatsappLink('0912345678')).toBe('https://wa.me/218912345678');
    expect(whatsappLink('912345678')).toBe('https://wa.me/218912345678');
  });

  it('يترك الأرقام الدولية كما هي', () => {
    expect(whatsappLink('218912345678')).toBe('https://wa.me/218912345678');
    expect(whatsappLink('00218912345678')).toBe('https://wa.me/218912345678');
    expect(whatsappLink('+966501234567', '966')).toBe('https://wa.me/966501234567');
  });
});
