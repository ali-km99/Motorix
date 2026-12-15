<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiGet, apiPost } from '../../core/api/client';
import type { DocumentDto, MaintenanceOrderDto } from '../../core/api/types';
import { useAuthStore } from '../../core/auth/store';
import { money, formatDate } from '../../shared/utils/format';
import { COST_TREATMENTS } from '../../shared/utils/labels';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';
import DocumentsTable from '../../shared/components/DocumentsTable.vue';
import ConfirmDialog from '../../shared/components/ConfirmDialog.vue';

const auth = useAuthStore();
const table = ref<InstanceType<typeof DocumentsTable> | null>(null);
const error = ref<unknown>(null);
const loading = ref(false);
const detail = ref<MaintenanceOrderDto | null>(null);
const detailDialog = ref(false);
const action = ref<'post' | 'reverse' | null>(null);
const reverseReason = ref('');

async function load(): Promise<void> {
  error.value = null;
  try {
    await table.value?.reload();
  } catch (e) {
    error.value = e;
  }
}

async function showDetail(doc: DocumentDto): Promise<void> {
  error.value = null;
  try {
    detail.value = await apiGet<MaintenanceOrderDto>(`/api/v1/finance/maintenance-orders/${doc.id}`);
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
      await apiPost(`/api/v1/finance/maintenance-orders/${id}/post`, undefined, true);
    } else {
      await apiPost(`/api/v1/finance/maintenance-orders/${id}/reverse`, { reason: reverseReason.value }, true);
    }
    action.value = null;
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
    <PageHeader title="أوامر الصيانة" subtitle="الصيانة: رأسمالية (قبل البيع فقط) أو تشغيلية — الدفعات لا تُنشئ تكلفة">
      <template #actions>
        <v-btn v-if="auth.can('CostsManage')" color="primary" prepend-icon="mdi-plus" :to="{ name: 'maintenance-order-new' }">أمر جديد</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <DocumentsTable ref="table" :doc-type="3" title="الأوامر" @select="showDetail" />

    <v-dialog v-model="detailDialog" max-width="560">
      <v-card v-if="detail">
        <v-card-title>أمر صيانة {{ detail.docNumber }}</v-card-title>
        <v-card-text>
          <v-table density="compact">
            <tbody>
              <tr><td>السيارة</td><td class="text-start">#{{ detail.carId }}</td></tr>
              <tr><td>المركز</td><td class="text-start">#{{ detail.centerId }}</td></tr>
              <tr><td>العطل</td><td class="text-start">{{ detail.issueDescription }}</td></tr>
              <tr><td>المعالجة</td><td class="text-start">{{ COST_TREATMENTS[detail.treatment] ?? detail.treatment }}</td></tr>
              <tr><td>التاريخ</td><td class="text-start">{{ formatDate(detail.docDate) }}</td></tr>
              <tr><td>المبلغ</td><td class="text-start">{{ money(detail.originalAmount, detail.currencyCode) }}</td></tr>
              <tr><td>المتبقي</td><td class="text-start">{{ money(detail.outstandingFunctional) }}</td></tr>
            </tbody>
          </v-table>
        </v-card-text>
        <v-card-actions>
          <v-btn v-if="detail.status === 0 && auth.can('CostsManage')" color="success" variant="tonal" @click="action = 'post'">ترحيل</v-btn>
          <v-btn v-if="detail.status === 1 && auth.can('CostsManage')" color="error" variant="tonal" @click="action = 'reverse'">عكس</v-btn>
          <v-spacer />
          <v-btn variant="text" @click="detailDialog = false">إغلاق</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <ConfirmDialog
      :model-value="action !== null"
      :title="action === 'post' ? 'ترحيل أمر الصيانة' : 'عكس أمر الصيانة'"
      confirm-text="تأكيد"
      :confirm-color="action === 'reverse' ? 'error' : 'primary'"
      :loading="loading"
      @confirm="applyAction"
      @update:model-value="(v: boolean) => { if (!v) action = null; }"
    >
      <v-textarea v-if="action === 'reverse'" v-model="reverseReason" label="السبب *" rows="2" />
      <div v-else>تأكيد الترحيل؟ (الرسملة قبل البيع فقط — 400 بعد البيع)</div>
    </ConfirmDialog>
  </div>
</template>
