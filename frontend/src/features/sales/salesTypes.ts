/** أنواع محلية لشاشة المبيعات. */
export interface CogsAdjustmentish {
  reason: string;
  attachmentUrl: string;
  currencyCode: string;
  originalAmount: number;
  recognitionRate: number | null;
  notes: string;
}

export type { DocumentDto, SaleDto } from '../../core/api/types';
