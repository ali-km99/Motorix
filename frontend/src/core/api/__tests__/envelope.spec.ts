import { describe, expect, it } from 'vitest';
import { ApiRequestError, unwrap, type ApiResponse } from '../envelope';

describe('envelope — غلاف الاستجابة الموحد', () => {
  it('يفك النجاح ويعيد data', () => {
    const payload: ApiResponse<{ id: number }> = { success: true, data: { id: 7 }, traceId: 't-1' };
    expect(unwrap(payload)).toEqual({ id: 7 });
  });

  it('يرمي ApiRequestError برسالة الباك وcode وتفاصيل الحقول', () => {
    const payload: ApiResponse<unknown> = {
      success: false,
      error: {
        code: 'VALIDATION',
        message: 'بيانات غير صالحة',
        details: { amount: ['المبلغ مطلوب'] },
      },
      traceId: 't-2',
    };
    try {
      unwrap(payload);
      expect.fail('كان يجب أن يرمي');
    } catch (e) {
      expect(e).toBeInstanceOf(ApiRequestError);
      const error = e as ApiRequestError;
      expect(error.message).toBe('بيانات غير صالحة');
      expect(error.code).toBe('VALIDATION');
      expect(error.details?.amount).toEqual(['المبلغ مطلوب']);
    }
  });

  it('يرمي عند نجاح بلا data', () => {
    const payload: ApiResponse<unknown> = { success: true, traceId: 't-3' };
    expect(() => unwrap(payload)).toThrow(ApiRequestError);
  });
});
