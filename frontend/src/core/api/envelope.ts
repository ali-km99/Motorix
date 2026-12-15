/** غلاف الاستجابة الموحد — مطابق لـ ApiResponse<T> في الباك (success/data/error/traceId). */
export interface ApiErrorShape {
  code: string;
  message: string;
  details?: Record<string, string[]>;
}

export interface ApiResponse<T> {
  success: boolean;
  data?: T;
  error?: ApiErrorShape;
  traceId: string;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}

/** خطأ مطبَّق بعد فك الغلاف — يحمل رسالة الباك العربية + الكود + تفاصيل الحقول. */
export class ApiRequestError extends Error {
  code: string;
  status: number;
  details?: Record<string, string[]>;

  constructor(message: string, code = 'UNKNOWN', status = 0, details?: Record<string, string[]>) {
    super(message);
    this.name = 'ApiRequestError';
    this.code = code;
    this.status = status;
    this.details = details;
  }
}

export function unwrap<T>(payload: ApiResponse<T>): T {
  if (payload.success && payload.data !== undefined) {
    return payload.data;
  }
  throw new ApiRequestError(
    payload.error?.message ?? 'استجابة غير متوقعة من الخادم',
    payload.error?.code ?? 'UNKNOWN',
    0,
    payload.error?.details,
  );
}
