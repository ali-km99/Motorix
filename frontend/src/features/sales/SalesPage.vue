<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiGet, apiPost } from '../../core/api/client';
import type { CogsAdjustmentish, DocumentDto, SaleDto } from './salesTypes';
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
const detail = ref<SaleDto | null>(null);
const detailDialog = ref(false);
const action = ref<'post' | 'reverse' | 'cogs' | null>(null);
const reverseReason = ref('');

const cogsForm = ref<CogsAdjustmentish>({
  reason: '',
  attachmentUrl: '',
  currencyCode: 'LYD',
  originalAmount: 0,
  recognitionRate: null,
  notes: '',
});

async function showDetail(doc: DocumentDto): Promise<void> {
  error.value = null;
  try {
    detail.value = await apiGet<SaleDto>(`/api/v1/finance/sales/${doc.id}`);
    detailDialog.value = true;
  } catch (e) {
    error.value = e;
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
      await apiPost(`/api/v1/finance/sales/${id}/post`, undefined, true);
    } else if (action.value === 'reverse') {
      await apiPost(`/api/v1/finance/sales/${id}/reverse`, { reason: reverseReason.value }, true);
    } else {
      // تعديل تكلفة بعد البيع — الشروط الستة (OD-3): سبب + مرفق + صلاحية + فترة مفتوحة.
      await apiPost('/api/v1/finance/cogs-adjustments', {
        saleDocumentId: id,
        reason: cogsForm.value.reason,
        attachmentUrl: cogsForm.value.attachmentUrl || null,
        currencyCode: cogsForm.value.currencyCode,
        originalAmount: cogsForm.value.originalAmount,
        recognitionRate: cogsForm.value.recognitionRate,
        notes: cogsForm.value.notes || null,
      }, true);
    }
    action.value = null;
    detailDialog.value = false;
    await table.value?.reload();
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

onMounted(() => void table.value?.reload());
</script>

<template>
  <div>
    <PageHeader title="المبيعات" subtitle="snapshot للتكلفة والربح عند الترحيل — لا يتحرك بعده (تعديلات COGS بمستند موثّق)">
      <template #actions>
        <v-btn v-if="auth.can('SalesCreate')" color="primary" prepend-icon="mdi-plus" :to="{ name: 'sale-new' }">بيع جديد</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <DocumentsTable ref="table" :doc-type="5" title="المبيعات" @select="showDetail" />

    <v-dialog v-model="detailDialog" max-width="640">
      <v-card v-if="detail">
        <v-card-title>بيع {{ detail.docNumber }}</v-card-title>
        <v-card-text>
          <v-table density="compact" class="mb-3">
            <tbody>
              <tr><td>السيارة</td><td class="text-start">#{{ detail.carId }}</td></tr>
              <tr><td>العميل</td><td class="text-start">#{{ detail.customerId }}</td></tr>
              <tr><td>التاريخ</td><td class="text-start">{{ formatDate(detail.docDate) }}</td></tr>
              <tr><td>المبلغ</td><td class="text-start">{{ money(detail.originalAmount, detail.currencyCode) }}</td></tr>
              <tr><td>المعادل الوظيفي</td><td class="text-start">{{ money(detail.functionalAmount) }}</td></tr>
              <tr><td>COGS (snapshot)</td><td class="text-start">{{ money(detail.cogsSnapshot) }}</td></tr>
              <tr class="font-weight-bold"><td>الربح (snapshot)</td><td class="text-start">{{ money(detail.grossProfitSnapshot) }}</td></tr>
              <tr><td>المتبقي</td><td class="text-start">{{ money(detail.outstandingFunctional) }}</td></tr>
              <tr><td>حالة الدفع</td><td class="text-start">{{ detail.paymentState }}</td></tr>
            </tbody>
          </v-table>
          <div v-if="detail.installments.length" class="text-subtitle-2 mb-1">الأقساط</div>
          <v-table v-if="detail.installments.length" density="compact">
            <tbody>
              <tr v-for="inst in detail.installments" :key="inst.id">
                <td>{{ formatDate(inst.dueDate) }}</td>
                <td>{{ money(inst.originalAmount, detail.currencyCode) }}</td>
                <td>المدفوع: {{ money(inst.paidFunctional) }}</td>
              </tr>
            </tbody>
          </v-table>
        </v-card-text>
        <v-card-actions class="flex-wrap ga-2 px-4 pb-4">
          <v-btn v-if="detail.status === 0 && auth.can('SalesCreate')" color="success" variant="tonal" @click="action = 'post'">ترحيل</v-btn>
          <v-btn v-if="detail.status === 1 && auth.can('CogsAdjust')" color="warning" variant="tonal" @click="action = 'cogs'">تعديل COGS</v-btn>
          <v-btn v-if="detail.status === 1 && auth.can('SalesCreate')" color="error" variant="tonal" @click="action = 'reverse'">عكس</v-btn>
          <v-spacer />
          <v-btn variant="text" @click="detailDialog = false">إغلاق</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <ConfirmDialog
      :model-value="action !== null && action !== 'cogs'"
      :title="action === 'post' ? 'ترحيل البيع' : 'عكس البيع'"
      confirm-text="تأكيد"
      :confirm-color="action === 'reverse' ? 'error' : 'primary'"
      :loading="loading"
      @confirm="applyAction"
      @update:model-value="(v: boolean) => { if (!v) action = null; }"
    >
      <v-textarea v-if="action === 'reverse'" v-model="reverseReason" label="السبب *" rows="2" />
      <div v-else>تأكيد ترحيل البيع؟ (تُثبَّت COGS والربح snapshot)</div>
    </ConfirmDialog>

    <!-- تعديل COGS بعد البيع (OD-3) -->
    <v-dialog :model-value="action === 'cogs'" max-width="560" @update:model-value="(v: boolean) => { if (!v) action = null; }">
      <v-card>
        <v-card-title>تعديل تكلفة بعد البيع (OD-3)</v-card-title>
        <v-card-text>
          <v-alert type="info" variant="tonal" density="compact" class="mb-3">
            الشروط الستة: سبب + مرفق مؤيد + صلاحية CogsAdjust + فترة مفتوحة + لا تعديل snapshot + Audit Trail.
          </v-alert>
          <v-textarea v-model="cogsForm.reason" label="السبب *" rows="2" class="mb-2" />
          <v-text-field v-model="cogsForm.attachmentUrl" label="رابط المرفق المؤيد *" class="mb-2" />
          <v-row dense>
            <v-col cols="4"><v-text-field v-model="cogsForm.currencyCode" label="العملة *" /></v-col>
            <v-col cols="4"><v-text-field v-model.number="cogsForm.originalAmount" type="number" label="المبلغ *" /></v-col>
            <v-col cols="4"><v-text-field v-model.number="cogsForm.recognitionRate" type="number" label="سعر الاعتراف" /></v-col>
          </v-row>
          <v-text-field v-model="cogsForm.notes" label="ملاحظات" />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="action = null">إلغاء</v-btn>
          <v-btn color="primary" :loading="loading" @click="applyAction">إنشاء التعديل</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
