<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { apiGet, apiPost } from '../../core/api/client';
import type { CashboxDto, CreateExchangeDealRequest, DocumentDto, ExchangeDealDto } from '../../core/api/types';
import { useAuthStore } from '../../core/auth/store';
import { money, formatDate } from '../../shared/utils/format';
import { COMMISSION_TREATMENTS, PAYMENT_METHODS } from '../../shared/utils/labels';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';
import DocumentsTable from '../../shared/components/DocumentsTable.vue';
import ConfirmDialog from '../../shared/components/ConfirmDialog.vue';

const auth = useAuthStore();
const table = ref<InstanceType<typeof DocumentsTable> | null>(null);
const cashboxes = ref<CashboxDto[]>([]);
const error = ref<unknown>(null);
const loading = ref(false);

const dialog = ref(false);
const detail = ref<ExchangeDealDto | null>(null);
const detailDialog = ref(false);
const reverseTarget = ref<DocumentDto | null>(null);
const reverseReason = ref('');

const form = ref({
  paidCashboxId: 0,
  receivedCashboxId: 0,
  paidAmount: 0,
  receivedAmount: 0,
  referenceRate: null as number | null,
  counterpartyName: '',
  counterpartyContact: '',
  notes: '',
  occurredAt: new Date().toISOString().slice(0, 10),
  withCommission: false,
  commission: { amount: 0, currencyCode: '', paymentMethod: 0, treatment: 0, justification: '' },
});

const effectiveRate = computed(() =>
  form.value.paidAmount > 0 && form.value.receivedAmount > 0 ? form.value.receivedAmount / form.value.paidAmount : 0,
);

const rules = {
  required: (v: unknown) => !!v || 'هذا الحقل مطلوب',
  positive: (v: number) => v > 0 || 'المبلغ يجب أن يكون أكبر من صفر',
};

async function load(): Promise<void> {
  error.value = null;
  try {
    cashboxes.value = await apiGet<CashboxDto[]>('/api/v1/finance/cashboxes');
    await table.value?.reload();
  } catch (e) {
    error.value = e;
  }
}

function openCreate(): void {
  form.value = {
    paidCashboxId: 0,
    receivedCashboxId: 0,
    paidAmount: 0,
    receivedAmount: 0,
    referenceRate: null,
    counterpartyName: '',
    counterpartyContact: '',
    notes: '',
    occurredAt: new Date().toISOString().slice(0, 10),
    withCommission: false,
    commission: { amount: 0, currencyCode: '', paymentMethod: 0, treatment: 0, justification: '' },
  };
  dialog.value = true;
}

async function save(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    const request: CreateExchangeDealRequest = {
      paidCashboxId: form.value.paidCashboxId,
      receivedCashboxId: form.value.receivedCashboxId,
      paidAmount: form.value.paidAmount,
      receivedAmount: form.value.receivedAmount,
      referenceRate: form.value.referenceRate,
      counterpartyName: form.value.counterpartyName || null,
      counterpartyContact: form.value.counterpartyContact || null,
      notes: form.value.notes || null,
      occurredAt: form.value.occurredAt || null,
      commission: form.value.withCommission
        ? {
            amount: form.value.commission.amount,
            currencyCode: form.value.commission.currencyCode || null,
            paymentMethod: form.value.commission.paymentMethod,
            treatment: form.value.commission.treatment,
            justification: form.value.commission.justification || null,
          }
        : null,
    };
    await apiPost('/api/v1/finance/exchange-deals', request, true);
    dialog.value = false;
    await load();
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

async function showDetail(doc: DocumentDto): Promise<void> {
  error.value = null;
  try {
    detail.value = await apiGet<ExchangeDealDto>(`/api/v1/finance/exchange-deals/${doc.id}`);
    detailDialog.value = true;
  } catch (e) {
    error.value = e;
  }
}

async function applyReverse(): Promise<void> {
  if (!reverseTarget.value) {
    return;
  }
  loading.value = true;
  try {
    await apiPost(`/api/v1/finance/exchange-deals/${reverseTarget.value.id}/reverse`, { reason: reverseReason.value }, true);
    reverseTarget.value = null;
    reverseReason.value = '';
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
    <PageHeader title="الصرافة" subtitle="صفقات شراء/بيع العملات — خزينة مدفوعة مقابل مستلمة وسعر صرف فعلي موثّق">
      <template #actions>
        <v-btn v-if="auth.can('ExchangeCreate')" color="primary" prepend-icon="mdi-plus" @click="openCreate">صفقة جديدة</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <DocumentsTable ref="table" :doc-type="6" title="صفقات الصرافة" @select="showDetail" />

    <!-- إنشاء صفقة -->
    <v-dialog v-model="dialog" max-width="640">
      <v-card>
        <v-card-title>صفقة صرافة جديدة</v-card-title>
        <v-card-text>
          <v-row dense>
            <v-col cols="6">
              <v-select
                v-model="form.paidCashboxId"
                :items="cashboxes.map((b) => ({ value: b.id, title: `${b.name} (${b.currencyCode})` }))"
                label="الخزينة المدفوعة *"
                :rules="[rules.required]"
              />
            </v-col>
            <v-col cols="6">
              <v-select
                v-model="form.receivedCashboxId"
                :items="cashboxes.map((b) => ({ value: b.id, title: `${b.name} (${b.currencyCode})` }))"
                label="الخزينة المستلمة *"
                :rules="[rules.required]"
              />
            </v-col>
            <v-col cols="6"><v-text-field v-model.number="form.paidAmount" type="number" label="المبلغ المدفوع *" :rules="[rules.required, rules.positive]" /></v-col>
            <v-col cols="6"><v-text-field v-model.number="form.receivedAmount" type="number" label="المبلغ المستلم *" :rules="[rules.required, rules.positive]" /></v-col>
            <v-col cols="6">
              <v-text-field :model-value="effectiveRate ? effectiveRate.toFixed(6) : ''" label="سعر الصرف الفعلي (محسوب)" readonly />
            </v-col>
            <v-col cols="6"><v-text-field v-model.number="form.referenceRate" type="number" label="السعر المرجعي (اختياري — memo)" /></v-col>
            <v-col cols="6"><v-text-field v-model="form.counterpartyName" label="اسم الطرف" /></v-col>
            <v-col cols="6"><v-text-field v-model="form.counterpartyContact" label="اتصال الطرف" /></v-col>
            <v-col cols="6"><v-text-field v-model="form.occurredAt" type="date" label="التاريخ" /></v-col>
            <v-col cols="12"><v-textarea v-model="form.notes" label="ملاحظات" rows="2" /></v-col>
            <v-col cols="12"><v-switch v-model="form.withCommission" label="عمولة صرافة" color="primary" hide-details /></v-col>
            <template v-if="form.withCommission">
              <v-col cols="4"><v-text-field v-model.number="form.commission.amount" type="number" label="مبلغ العمولة" /></v-col>
              <v-col cols="4"><v-text-field v-model="form.commission.currencyCode" label="عملة العمولة" /></v-col>
              <v-col cols="4">
                <v-select
                  v-model="form.commission.paymentMethod"
                  :items="Object.entries(PAYMENT_METHODS).map(([value, title]) => ({ value: Number(value), title }))"
                  label="طريقة الدفع"
                />
              </v-col>
              <v-col cols="6">
                <v-select
                  v-model="form.commission.treatment"
                  :items="Object.entries(COMMISSION_TREATMENTS).map(([value, title]) => ({ value: Number(value), title }))"
                  label="المعالجة"
                  hint="الرأسمال يتطلب تبريراً وتخصيص سيارات (قرار OD-1)"
                  persistent-hint
                />
              </v-col>
              <v-col cols="6">
                <v-text-field v-model="form.commission.justification" label="التبرير (إلزامي للرأسمال)" :disabled="form.commission.treatment === 0" />
              </v-col>
            </template>
          </v-row>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="dialog = false">إلغاء</v-btn>
          <v-btn color="primary" :loading="loading" @click="save">إنشاء</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- التفاصيل -->
    <v-dialog v-model="detailDialog" max-width="560">
      <v-card v-if="detail">
        <v-card-title>صفقة صرافة {{ detail.docNumber }}</v-card-title>
        <v-card-text>
          <v-table density="compact">
            <tbody>
              <tr><td>التاريخ</td><td class="text-start">{{ formatDate(detail.docDate) }}</td></tr>
              <tr><td>المبلغ المدفوع</td><td class="text-start">{{ money(detail.paidAmount) }}</td></tr>
              <tr><td>المبلغ المستلم</td><td class="text-start">{{ money(detail.receivedAmount) }}</td></tr>
              <tr><td>سعر الصرف الفعلي</td><td class="text-start">{{ detail.effectiveRate }}</td></tr>
              <tr><td>السعر المرجعي</td><td class="text-start">{{ detail.referenceRate ?? '—' }}</td></tr>
              <tr><td>الطرف</td><td class="text-start">{{ detail.counterpartyName ?? '—' }}</td></tr>
            </tbody>
          </v-table>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="detailDialog = false">إغلاق</v-btn>
          <v-btn
            v-if="auth.can('ExchangeCreate') && detail.status === 1"
            color="error"
            variant="tonal"
            @click="detailDialog = false; reverseTarget = { ...detail, id: detail.documentId } as unknown as DocumentDto"
          >
            عكس
          </v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <ConfirmDialog
      :model-value="reverseTarget !== null"
      title="عكس صفقة صرافة"
      confirm-text="عكس"
      confirm-color="error"
      @confirm="applyReverse"
      @update:model-value="(v: boolean) => { if (!v) reverseTarget = null; }"
    >
      <v-textarea v-model="reverseReason" label="سبب العكس *" rows="2" />
    </ConfirmDialog>
  </div>
</template>
