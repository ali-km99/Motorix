<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiGet, apiPost } from '../../core/api/client';
import type {
  CashboxDto,
  CollectionDto,
  CreateCollectionRequest,
  CustomerBalanceDto,
  CustomerDto,
  DocumentDto,
  PagedResult,
} from '../../core/api/types';
import { useAuthStore } from '../../core/auth/store';
import { money, formatDate } from '../../shared/utils/format';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';
import DocumentsTable from '../../shared/components/DocumentsTable.vue';
import ConfirmDialog from '../../shared/components/ConfirmDialog.vue';

const auth = useAuthStore();
const table = ref<InstanceType<typeof DocumentsTable> | null>(null);
const customers = ref<CustomerDto[]>([]);
const cashboxes = ref<CashboxDto[]>([]);
const error = ref<unknown>(null);
const loading = ref(false);

const dialog = ref(false);
const saving = ref(false);
const detail = ref<CollectionDto | null>(null);
const detailDialog = ref(false);
const reverseTarget = ref<DocumentDto | null>(null);
const reverseReason = ref('');
const balanceCustomerId = ref<number | null>(null);
const balance = ref<CustomerBalanceDto | null>(null);

const form = ref({
  customerId: 0,
  cashboxId: 0,
  amount: 0,
  occurredAt: new Date().toISOString().slice(0, 10),
  notes: '',
  withApplication: false,
  application: { targetDocumentId: 0, targetInstallmentId: null as number | null, appliedOriginal: 0, appliedFunctional: 0, notes: '' },
});

const rules = {
  required: (v: unknown) => !!v || 'هذا الحقل مطلوب',
  positive: (v: number) => v > 0 || 'المبلغ يجب أن يكون أكبر من صفر',
};

async function load(): Promise<void> {
  error.value = null;
  try {
    const [customerPage, cashboxList] = await Promise.all([
      apiGet<PagedResult<CustomerDto>>('/api/v1/customers', { page: 1, pageSize: 50 }),
      apiGet<CashboxDto[]>('/api/v1/finance/cashboxes'),
    ]);
    customers.value = customerPage.items;
    cashboxes.value = cashboxList;
    await table.value?.reload();
  } catch (e) {
    error.value = e;
  }
}

async function lookupBalance(): Promise<void> {
  if (!balanceCustomerId.value) {
    return;
  }
  try {
    balance.value = await apiGet<CustomerBalanceDto>(`/api/v1/finance/customers/${balanceCustomerId.value}/balance`);
  } catch (e) {
    error.value = e;
  }
}

function openCreate(): void {
  form.value = {
    customerId: 0,
    cashboxId: 0,
    amount: 0,
    occurredAt: new Date().toISOString().slice(0, 10),
    notes: '',
    withApplication: false,
    application: { targetDocumentId: 0, targetInstallmentId: null, appliedOriginal: 0, appliedFunctional: 0, notes: '' },
  };
  dialog.value = true;
}

async function save(): Promise<void> {
  saving.value = true;
  error.value = null;
  try {
    const request: CreateCollectionRequest = {
      customerId: form.value.customerId,
      cashboxId: form.value.cashboxId,
      amount: form.value.amount,
      applications: form.value.withApplication && form.value.application.targetDocumentId
        ? [{
            targetDocumentId: form.value.application.targetDocumentId,
            targetInstallmentId: form.value.application.targetInstallmentId,
            appliedOriginal: form.value.application.appliedOriginal,
            appliedFunctional: form.value.application.appliedFunctional,
            notes: form.value.application.notes || null,
          }]
        : null,
      occurredAt: form.value.occurredAt || null,
      notes: form.value.notes || null,
    };
    await apiPost('/api/v1/finance/collections', request, true);
    dialog.value = false;
    await load();
  } catch (e) {
    error.value = e;
  } finally {
    saving.value = false;
  }
}

async function showDetail(doc: DocumentDto): Promise<void> {
  error.value = null;
  try {
    detail.value = await apiGet<CollectionDto>(`/api/v1/finance/collections/${doc.id}`);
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
    await apiPost(`/api/v1/finance/collections/${reverseTarget.value.id}/reverse`, { reason: reverseReason.value }, true);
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
    <PageHeader title="التحصيلات" subtitle="تحصيلات العملاء — إسناد على المبيعات/الأقساط ورصيد العميل مشتق">
      <template #actions>
        <v-btn v-if="auth.can('SalesCreate')" color="primary" prepend-icon="mdi-plus" @click="openCreate">تحصيل جديد</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <v-card class="mb-4">
      <v-card-text>
        <v-row dense>
          <v-col cols="12" md="4">
            <v-select v-model="balanceCustomerId" :items="customers.map((c) => ({ value: c.id, title: c.name }))" label="رصيد عميل" hide-details />
          </v-col>
          <v-col cols="2" class="d-flex align-center">
            <v-btn variant="tonal" color="primary" @click="lookupBalance">استعلام</v-btn>
          </v-col>
          <v-col v-if="balance" cols="6" class="d-flex align-center">
            <span class="text-medium-emphasis">الرصيد المستحق:</span>
            <strong class="ms-2">{{ money(balance.outstandingFunctional) }}</strong>
          </v-col>
        </v-row>
      </v-card-text>
    </v-card>

    <DocumentsTable ref="table" :doc-type="7" party="customer" title="التحصيلات" @select="showDetail" />

    <v-dialog v-model="dialog" max-width="560">
      <v-card>
        <v-card-title>تحصيل عميل</v-card-title>
        <v-card-text>
          <v-row dense>
            <v-col cols="6">
              <v-select v-model="form.customerId" :items="customers.map((c) => ({ value: c.id, title: c.name }))" label="العميل *" :rules="[rules.required]" />
            </v-col>
            <v-col cols="6">
              <v-select v-model="form.cashboxId" :items="cashboxes.map((b) => ({ value: b.id, title: `${b.name} (${b.currencyCode})` }))" label="الخزينة *" :rules="[rules.required]" />
            </v-col>
            <v-col cols="6"><v-text-field v-model.number="form.amount" type="number" label="المبلغ *" :rules="[rules.required, rules.positive]" /></v-col>
            <v-col cols="6"><v-text-field v-model="form.occurredAt" type="date" label="التاريخ" /></v-col>
            <v-col cols="12"><v-textarea v-model="form.notes" label="ملاحظات" rows="2" /></v-col>
            <v-col cols="12"><v-switch v-model="form.withApplication" label="إسناد على بيع/قسط" color="primary" hide-details /></v-col>
            <template v-if="form.withApplication">
              <v-col cols="6"><v-text-field v-model.number="form.application.targetDocumentId" type="number" label="المستند الهدف (ID) *" :rules="[rules.required]" /></v-col>
              <v-col cols="6"><v-text-field v-model.number="form.application.targetInstallmentId" type="number" label="قسط (اختياري)" /></v-col>
              <v-col cols="6"><v-text-field v-model.number="form.application.appliedOriginal" type="number" label="المبلغ المُسند (عملة المستند)" /></v-col>
              <v-col cols="6"><v-text-field v-model.number="form.application.appliedFunctional" type="number" label="المبلغ المُسند (وظيفي)" /></v-col>
            </template>
          </v-row>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="dialog = false">إلغاء</v-btn>
          <v-btn color="primary" :loading="saving" @click="save">حفظ</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="detailDialog" max-width="560">
      <v-card v-if="detail">
        <v-card-title>تحصيل {{ detail.docNumber }}</v-card-title>
        <v-card-text>
          <v-table density="compact">
            <tbody>
              <tr><td>التاريخ</td><td class="text-start">{{ formatDate(detail.docDate) }}</td></tr>
              <tr><td>العميل</td><td class="text-start">#{{ detail.customerId }}</td></tr>
              <tr><td>المبلغ</td><td class="text-start">{{ money(detail.originalAmount, detail.currencyCode) }}</td></tr>
              <tr><td>المعادل الوظيفي</td><td class="text-start">{{ money(detail.functionalAmount) }}</td></tr>
            </tbody>
          </v-table>
        </v-card-text>
        <v-card-actions>
          <v-btn
            v-if="detail.status === 1 && auth.can('SalesCreate')"
            color="error"
            variant="tonal"
            @click="detailDialog = false; reverseTarget = { id: detail.documentId } as DocumentDto"
          >
            عكس
          </v-btn>
          <v-spacer />
          <v-btn variant="text" @click="detailDialog = false">إغلاق</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <ConfirmDialog
      :model-value="reverseTarget !== null"
      title="عكس التحصيل"
      confirm-text="عكس"
      confirm-color="error"
      :loading="loading"
      @confirm="applyReverse"
      @update:model-value="(v: boolean) => { if (!v) reverseTarget = null; }"
    >
      <v-textarea v-model="reverseReason" label="سبب العكس *" rows="2" />
    </ConfirmDialog>
  </div>
</template>
