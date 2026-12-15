import { apiPost } from '../../core/api/client';

/** أنواع أحداث السوق (MarketplaceEventType في الباك). */
export const EVENT_VIEW = 0;
export const EVENT_CONTACT = 1;
export const EVENT_WHATSAPP = 2;

/** تسجيل حدث (مشاهدة/اتصال/واتساب) — بلا انتظار ولا إظهار أخطاء للمتصفح. */
export function trackEvent(slug: string, eventType: number): void {
  void apiPost(`/api/v1/marketplace/cars/${encodeURIComponent(slug)}/events`, { eventType }).catch(() => {
    // التتبع لا يُعطّل تجربة المستخدم أبداً.
  });
}

/** رقم واتساب دولي للرابط: يزيل الصفر الleading ويربط بالدولة (افتراضي ليبيا 218). */
export function whatsappLink(phone: string, countryCode = '218'): string {
  const digits = phone.replace(/\D/g, '');
  const normalized = digits.startsWith('00') ? digits.slice(2) : digits.startsWith(countryCode) ? digits : `${countryCode}${digits.replace(/^0+/, '')}`;
  return `https://wa.me/${normalized}`;
}
