import { reactive, ref } from 'vue';
import { apiGet } from '../../core/api/client';
import type { DocumentDto, PagedResult } from './documentTypes';

export interface DocumentFilter {
  docType?: number | null;
  status?: number | null;
  from?: string | null;
  to?: string | null;
  search?: string | null;
  /** تمييز الطرف: supplier (دفعات الموردين) / customer (تحصيلات العملاء). */
  party?: string | null;
  page: number;
  pageSize: number;
}

/** قوائم المستندات عبر GET /api/v1/finance/documents (العقد المعاد صياغته — المرحلة 14). */
export function useDocuments(defaults: Partial<DocumentFilter> = {}) {
  const items = ref<DocumentDto[]>([]);
  const total = ref(0);
  const loading = ref(false);
  const error = ref<unknown>(null);

  const filter = reactive<DocumentFilter>({
    docType: defaults.docType ?? null,
    status: defaults.status ?? null,
    from: defaults.from ?? null,
    to: defaults.to ?? null,
    search: defaults.search ?? null,
    party: defaults.party ?? null,
    page: defaults.page ?? 1,
    pageSize: defaults.pageSize ?? 20,
  });

  async function load(): Promise<void> {
    loading.value = true;
    error.value = null;
    try {
      const result = await apiGet<PagedResult<DocumentDto>>('/api/v1/finance/documents', {
        docType: filter.docType ?? undefined,
        status: filter.status ?? undefined,
        from: filter.from ?? undefined,
        to: filter.to ?? undefined,
        search: filter.search ?? undefined,
        party: filter.party ?? undefined,
        page: filter.page,
        pageSize: filter.pageSize,
      });
      items.value = result.items;
      total.value = result.totalCount;
    } catch (e) {
      error.value = e;
    } finally {
      loading.value = false;
    }
  }

  return { items, total, loading, error, filter, load };
}
