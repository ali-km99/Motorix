<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiGet, apiPost } from '../../core/api/client';
import type { DocumentDto, InstallmentDto, PurchaseInvoiceDto, SupplierDto } from '../../core/api/types';
import { useAuthStore } from '../../core/auth/store';
import { money, formatDate } from '../../shared/utils/format';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';
import DocumentsTable from '../../shared/components/DocumentsTable.vue';
import ConfirmDialog from '../../shared/components/ConfirmDialog.vue';

const auth = useAuthStore();
const table = ref<InstanceType<typeof DocumentsTable> | null>(null);
const error = ref<unknown>(null);
const loading = ref(false);
const suppliers = ref<SupplierDto[]>([]);

const detail = ref<PurchaseInvoiceDto | null>(null);
const detailDialog = ref(false);
const installments = ref<InstallmentDto[]>([]);

const action = ref<'post' | 'reverse' | 'replace' | 'installments' | null>(null);
const reason = ref('');
const installmentForm = ref({ dueDate: '', originalAmount: 0, notes: '' });

const rules = {
  required: (v: unknown) => !!v || 'هذا الحقل مطلوب',
  positive: (v: number) => v > 0 || 'المبلغ يجب أن يكون أكبر من صفر',
};

async function load(): Promise<void> {
  error.value = null;
  try {
    suppliers.value = await apiGet<SupplierDto[]>('/api/v1/finance/suppliers');
    await table.value?.reload();
  } catch (e) {
    error.value = e;
  }
}

function supplierName(id: number): string {
  return suppliers.value.find((s) => s.id === id)?.name ?? `#${id}`;
}

async function showDetail(doc: DocumentDto): Promise<void> {
  error.value = null;
  loading.value = true;
  try {
    detail.value = await apiGet<PurchaseInvoiceDto>(`/api/v1/finance/purchase-invoices/${doc.id}`);
    installments.value = await apiGet<InstallmentDto[]>('/api/v1/finance/installments', { targetDocumentId: doc.id });
    detailDialog.value = true;
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

async function applyAction(): Promise<void> {
  if (!detail.value || !action.value) {
    return;
  }
  loading.value = true;
  error.value = null;
  const id = detail.value.documentId;
  try {
    if (action.value === 'post') {
      await apiPost(`/api/v1/finance/purchase-invoices/${id}/post`, undefined, true);
    } else if (action.value === 'reverse') {
      await apiPost(`/api/v1/finance/purchase-invoices/${id}/reverse`, { reason: reason.value }, true);
    } else if (action.value === 'replace') {
      await apiPost(`/api/v1/finance/purchase-invoices/${id}/replace`, {
        reason: reason.value,
        supplierId: detail.value.supplierId,
        currencyCode: detail.value.currencyCode,
        docDate: detail.value.docDate.slice(0, 10),
        dueDate: detail.value.dueDate?.slice(0, 10) ?? null,
        recognitionRate: detail.value.recognitionRate,
        notes: detail.value.notes,
        lines: detail.value.lines.map((l) => ({ carId: l.carId, description: l.description, originalAmount: l.originalAmount, recognitionRate: l.recognitionRate })),
      }, true);
    } else if (action.value === 'installments') {
      await apiPost('/api/v1/finance/installments', {
        targetDocumentId: id,
        installments: [{ dueDate: installmentForm.value.dueDate, originalAmount: installmentForm.value.originalAmount, notes: installmentForm.value.notes || null }],
      }, true);
    }
    action.value = null;
    reason.value = '';
    detailDialog.value = false;
    await load();
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

onMounted(() => void load());
</script>

<template>
  <div>
    <PageHeader title="فواتير الشراء" subtitle="فواتير الموردين — أسطر بسيارات وعملات مع سعر اعتراف موثّق">
      <template #actions>
        <v-btn v-if="auth.can('PurchasesManage')" color="primary" prepend-icon="mdi-plus" :to="{ name: 'purchase-invoice-new' }">فاتورة جديدة</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <DocumentsTable ref="table" :doc-type="1" title="الفواتير" @select="showDetail" />

    <v-dialog v-model="detailDialog" max-width="720">
      <v-card v-if="detail">
        <v-card-title class="d-flex align-center">
          فاتورة {{ detail.docNumber }}
          <v-spacer />
          <v-chip size="small" variant="tonal">{{ detail.status === 1 ? 'مرحّلة' : detail.status === 0 ? 'مسودة' : 'مغلقة' }}</v-chip>
        </v-card-title>
        <v-card-text>
          <v-table density="compact" class="mb-4">
            <tbody>
              <tr><td>المورد</td><td class="text-start">{{ supplierName(detail.supplierId) }}</td></tr>
              <tr><td>التاريخ</td><td class="text-start">{{ formatDate(detail.docDate) }}</td></tr>
              <tr><td>الاستحقاق</td><td class="text-start">{{ formatDate(detail.dueDate) }}</td></tr>
              <tr><td>المبلغ</td><td class="text-start">{{ money(detail.originalAmount, detail.currencyCode) }}</td></tr>
              <tr><td>سعر الاعتراف</td><td class="text-start">{{ detail.recognitionRate }}</td></tr>
              <tr><td>المعادل الوظيفي</td><td class="text-start">{{ money(detail.functionalAmount) }}</td></tr>
              <tr><td>المدفوع</td><td class="text-start">{{ money(detail.paidFunctional) }}</td></tr>
              <tr class="font-weight-bold"><td>المتبقي</td><td class="text-start">{{ money(detail.outstandingFunctional) }}</td></tr>
            </tbody>
          </v-table>

          <div class="text-subtitle-2 mb-1">الأسطر</div>
          <v-table density="compact" class="mb-4">
            <thead>
              <tr><th>السيارة</th><th>الوصف</th><th>المبلغ</th><th>سعر الاعتراف</th></tr>
            </thead>
            <tbody>
              <tr v-for="line in detail.lines" :key="line.id">
                <td>#{{ line.carId }}</td>
                <td>{{ line.description ?? '—' }}</td>
                <td>{{ money(line.originalAmount, detail.currencyCode) }}</td>
                <td>{{ line.recognitionRate }}</td>
              </tr>
            </tbody>
          </v-table>

          <div v-if="installments.length" class="text-subtitle-2 mb-1">الأقساط</div>
          <v-table v-if="installments.length" density="compact">
            <tbody>
              <tr v-for="inst in installments" :key="inst.id">
                <td>{{ formatDate(inst.dueDate) }}</td>
                <td>{{ money(inst.originalAmount, detail.currencyCode) }}</td>
                <td>المدفوع: {{ money(inst.paidFunctional) }}</td>
              </tr>
            </tbody>
          </v-table>
        </v-card-text>
        <v-card-actions class="flex-wrap ga-2 px-4 pb-4">
          <v-btn v-if="detail.status === 0 && auth.can('PurchasesManage')" color="success" variant="tonal" @click="action = 'post'">ترحيل</v-btn>
          <v-btn v-if="detail.status === 1 && auth.can('PurchasesManage')" color="warning" variant="tonal" @click="action = 'installments'">إضافة قسط</v-btn>
          <v-btn v-if="detail.status === 1 && auth.can('PurchasesManage')" color="error" variant="tonal" @click="action = 'reverse'">عكس</v-btn>
          <v-btn v-if="detail.status === 1 && auth.can('PurchasesManage')" color="info" variant="tonal" @click="action = 'replace'">استبدال</v-btn>
          <v-spacer />
          <v-btn variant="text" @click="detailDialog = false">إغلاق</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <ConfirmDialog
      :model-value="action !== null"
      :title="action === 'post' ? 'ترحيل الفاتورة' : action === 'reverse' ? 'عكس الفاتورة' : action === 'replace' ? 'استبدال الفاتورة' : 'إضافة قسط'"
      confirm-text="تأكيد"
      :confirm-color="action === 'reverse' ? 'error' : 'primary'"
      :loading="loading"
      @confirm="applyAction"
      @update:model-value="(v: boolean) => { if (!v) action = null; }"
    >
      <v-textarea v-if="action === 'reverse' || action === 'replace'" v-model="reason" label="السبب *" rows="2" />
      <template v-else-if="action === 'installments'">
        <v-text-field v-model="installmentForm.dueDate" type="date" label="تاريخ الاستحقاق *" class="mb-2" />
        <v-text-field v-model.number="installmentForm.originalAmount" type="number" label="المبلغ *" :rules="[rules.required, rules.positive]" class="mb-2" />
        <v-text-field v-model="installmentForm.notes" label="ملاحظات" />
      </template>
      <div v-else>تأكيد ترحيل الفاتورة؟ (يولّد مكوّنات التكلفة والالتزام — لا يمكن تعديلاها بعد الترحيل)</div>
    </ConfirmDialog>
  </div>
</template>
