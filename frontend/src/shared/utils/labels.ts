/** تسميات الأرقام — مطابقة لـ enums الباك (BuildingBlocks/Constants). */

export const DOC_TYPES: Record<number, string> = {
  1: 'فاتورة شراء',
  2: 'مستند تكلفة',
  3: 'أمر صيانة',
  4: 'مصروف تشغيلي',
  5: 'بيع',
  6: 'صفقة صرافة',
  7: 'دفعة',
  8: 'تحويل',
  9: 'رصيد افتتاحي',
  10: 'تعديل توزيع',
  11: 'تعديل تكلفة بعد البيع',
  12: 'قيد يدوي',
  13: 'إعادة تقييم',
  14: 'قرض',
};

export const DOC_STATUS: Record<number, string> = {
  0: 'مسودة',
  1: 'مرحّل',
  2: 'معكوس',
  3: 'مستبدل',
};

export const DOC_STATUS_COLOR: Record<number, string> = {
  0: 'warning',
  1: 'success',
  2: 'error',
  3: 'info',
};

export const CASHBOX_TYPES: Record<number, string> = {
  0: 'نقدية',
  1: 'بنك',
};

export const ENTRY_DIRECTIONS: Record<number, string> = {
  0: 'قبض',
  1: 'صرف',
};

export const COST_TYPES: Record<number, string> = {
  0: 'شحن',
  1: 'جمارك',
  2: 'رسوم',
  3: 'أخرى',
};

export const COST_TREATMENTS: Record<number, string> = {
  0: 'رأأسمالي',
  1: 'تشغيلي',
};

export const ALLOCATION_METHODS: Record<number, string> = {
  0: 'يدوي',
  1: 'بالقيمة',
  2: 'بالوزن',
  3: 'بالتساوي',
  4: 'بالنسبة',
  5: 'بالعدد',
  6: 'نسبة يدوية',
};

export const COMMISSION_TREATMENTS: Record<number, string> = {
  0: 'مصروف',
  1: 'رأسمال إلى السيارات',
};

export const PAYMENT_METHODS: Record<number, string> = {
  0: 'نقد',
  1: 'تحويل',
  2: 'سداد',
  3: 'تجارو',
  4: 'تجارو باي',
  5: 'موبي مال',
  6: 'إدفع لي',
};

export const LISTING_STATUS: Record<number, string> = {
  0: 'مسودة',
  1: 'منشور',
  2: 'موقوف',
  3: 'مباع',
  4: 'مؤرشف',
};

export function docTypeLabel(value: number | null | undefined): string {
  return value == null ? '—' : (DOC_TYPES[value] ?? `نوع ${value}`);
}

export function docStatusLabel(value: number | null | undefined): string {
  return value == null ? '—' : (DOC_STATUS[value] ?? `حالة ${value}`);
}
