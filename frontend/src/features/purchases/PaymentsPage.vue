<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiGet, apiPost } from '../../core/api/client';
import type {
  CashboxDto,
  CreatePaymentRequest,
  DocumentDto,
  PaymentApplicationSpec,
  PaymentDto,
  SupplierDto,
} from '../../core/api/types';
import { useAuthStore } from '../../core/auth/store';
import { money, formatDate } from '../../shared/utils/format';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';
import DocumentsTable from '../../shared/components/DocumentsTable.vue';
import ConfirmDialog from '../../shared/components/ConfirmDialog.vue';

const auth = useAuthStore();
const table = ref<InstanceType<typeof DocumentsTable> | null>(null);
const suppliers = ref<SupplierDto[]>([]);
const cashboxes = ref<CashboxDto[]>([]);
const error = ref<unknown>(null);
const loading = ref(false);

const dialog = ref(false);
const saving = ref(false);
const detail = ref<PaymentDto | null>(null);
const detailDialog = ref(false);
const reverseTarget = ref<DocumentDto | null>(null);
const reverseReason = ref('');

const form = ref({
  supplierId: 0,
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
    const [supplierList, cashboxList] = await Promise.all([
      apiGet<SupplierDto[]>('/api/v1/finance/suppliers'),
      apiGet<CashboxDto[]>('/api/v1/finance/cashboxes'),
    ]);
    suppliers.value = supplierList;
    cashboxes.value = cashboxList;
    await table.value?.reload();
  } catch (e) {
    error.value = e;
  }
}

function openCreate(): void {
  form.value = {
    supplierId: 0,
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
    const applications: PaymentApplicationSpec[] | null = form.value.withApplication && form.value.application.targetDocumentId
      ? [{
          targetDocumentId: form.value.application.targetDocumentId,
          targetInstallmentId: form.value.application.targetInstallmentId,
          appliedOriginal: form.value.application.appliedOriginal,
          appliedFunctional: form.value.application.appliedFunctional,
          notes: form.value.application.notes || null,
        }]
      : null;
    const request: CreatePaymentRequest = {
      supplierId: form.value.supplierId,
      cashboxId: form.value.cashboxId,
      amount: form.value.amount,
      applications,
      occurredAt: form.value.occurredAt || null,
      notes: form.value.notes || null,
    };
    await apiPost('/api/v1/finance/payments', request, true);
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
    detail.value = await apiGet<PaymentDto>(`/api/v1/finance/payments/${doc.id}`);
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
    await apiPost(`/api/v1/finance/payments/${reverseTarget.value.id}/reverse`, { reason: reverseReason.value }, true);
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
    <PageHeader title="دفعات الموردين" subtitle="دفعات صادرة مع إسناد على الفواتير/الأقساط (الإسناد لا يتجاوز المستحق)">
      <template #actions>
        <v-btn v-if="auth.can('PurchasesManage')" color="primary" prepend-icon="mdi-plus" @click="openCreate">دفعة جديدة</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <DocumentsTable ref="table" :doc-type="7" party="supplier" title="الدفعات" @select="showDetail" />

    <v-dialog v-model="dialog" max-width="560">
      <v-card>
        <v-card-title>دفعة مورد</v-card-title>
        <v-card-text>
          <v-row dense>
            <v-col cols="6">
              <v-select v-model="form.supplierId" :items="suppliers.map((s) => ({ value: s.id, title: s.name }))" label="المورد *" :rules="[rules.required]" />
            </v-col>
            <v-col cols="6">
              <v-select v-model="form.cashboxId" :items="cashboxes.map((b) => ({ value: b.id, title: `${b.name} (${b.currencyCode})` }))" label="الخزينة *" :rules="[rules.required]" />
            </v-col>
            <v-col cols="6"><v-text-field v-model.number="form.amount" type="number" label="المبلغ *" :rules="[rules.required, rules.positive]" /></v-col>
            <v-col cols="6"><v-text-field v-model="form.occurredAt" type="date" label="التاريخ" /></v-col>
            <v-col cols="12"><v-textarea v-model="form.notes" label="ملاحظات" rows="2" /></v-col>
            <v-col cols="12"><v-switch v-model="form.withApplication" label="إسناد على فاتورة/قسط" color="primary" hide-details /></v-col>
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
        <v-card-title>دفعة {{ detail.docNumber }}</v-card-title>
        <v-card-text>
          <v-table density="compact">
            <tbody>
              <tr><td>التاريخ</td><td class="text-start">{{ formatDate(detail.docDate) }}</td></tr>
              <tr><td>المورد</td><td class="text-start">#{{ detail.supplierId }}</td></tr>
              <tr><td>المبلغ</td><td class="text-start">{{ money(detail.originalAmount, detail.currencyCode) }}</td></tr>
              <tr><td>المعادل الوظيفي</td><td class="text-start">{{ money(detail.functionalAmount) }}</td></tr>
            </tbody>
          </v-table>
          <div v-if="detail.applications.length" class="text-subtitle-2 mt-3 mb-1">الإسنادات</div>
          <v-table v-if="detail.applications.length" density="compact">
            <tbody>
              <tr v-for="app in detail.applications" :key="app.id">
                <td>المستند #{{ app.targetDocumentId }}</td>
                <td>{{ money(app.appliedOriginal) }}</td>
                <td>{{ money(app.appliedFunctional) }}</td>
              </tr>
            </tbody>
          </v-table>
        </v-card-text>
        <v-card-actions>
          <v-btn
            v-if="detail.status === 1 && auth.can('PurchasesManage')"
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
      title="عكس الدفعة"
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
