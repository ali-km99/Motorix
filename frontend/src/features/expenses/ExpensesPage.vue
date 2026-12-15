<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiGet, apiPost } from '../../core/api/client';
import type { DocumentDto, ExpenseDto } from '../../core/api/types';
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
const detail = ref<ExpenseDto | null>(null);
const detailDialog = ref(false);
const action = ref<'post' | 'reverse' | null>(null);
const reverseReason = ref('');

async function showDetail(doc: DocumentDto): Promise<void> {
  error.value = null;
  try {
    detail.value = await apiGet<ExpenseDto>(`/api/v1/finance/expenses/${doc.id}`);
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
      await apiPost(`/api/v1/finance/expenses/${id}/post`, undefined, true);
    } else {
      await apiPost(`/api/v1/finance/expenses/${id}/reverse`, { reason: reverseReason.value }, true);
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
    <PageHeader title="المصروفات التشغيلية" subtitle="تصنيف + مبلغ/عملة — لا تدخل تكلفة السيارة (LandedCost) إطلاقاً">
      <template #actions>
        <v-btn v-if="auth.can('ExpensesCreate')" color="primary" prepend-icon="mdi-plus" :to="{ name: 'expense-new' }">مصروف جديد</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <DocumentsTable ref="table" :doc-type="4" title="المصروفات" @select="showDetail" />

    <v-dialog v-model="detailDialog" max-width="560">
      <v-card v-if="detail">
        <v-card-title>مصروف {{ detail.docNumber }}</v-card-title>
        <v-card-text>
          <v-table density="compact">
            <tbody>
              <tr><td>التصنيف</td><td class="text-start">{{ detail.categoryName }}</td></tr>
              <tr><td>الوصف</td><td class="text-start">{{ detail.description ?? '—' }}</td></tr>
              <tr><td>التاريخ</td><td class="text-start">{{ formatDate(detail.docDate) }}</td></tr>
              <tr><td>المبلغ</td><td class="text-start">{{ money(detail.originalAmount, detail.currencyCode) }}</td></tr>
              <tr><td>المعادل الوظيفي</td><td class="text-start">{{ money(detail.functionalAmount) }}</td></tr>
              <tr><td>المتبقي</td><td class="text-start">{{ money(detail.outstandingFunctional) }}</td></tr>
            </tbody>
          </v-table>
        </v-card-text>
        <v-card-actions>
          <v-btn v-if="detail.status === 0 && auth.can('ExpensesEdit')" color="success" variant="tonal" @click="action = 'post'">ترحيل</v-btn>
          <v-btn v-if="detail.status === 1 && auth.can('ExpensesEdit')" color="error" variant="tonal" @click="action = 'reverse'">عكس</v-btn>
          <v-spacer />
          <v-btn variant="text" @click="detailDialog = false">إغلاق</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <ConfirmDialog
      :model-value="action !== null"
      :title="action === 'post' ? 'ترحيل المصروف' : 'عكس المصروف'"
      confirm-text="تأكيد"
      :confirm-color="action === 'reverse' ? 'error' : 'primary'"
      :loading="loading"
      @confirm="applyAction"
      @update:model-value="(v: boolean) => { if (!v) action = null; }"
    >
      <v-textarea v-if="action === 'reverse'" v-model="reverseReason" label="السبب *" rows="2" />
      <div v-else>تأكيد ترحيل المصروف؟</div>
    </ConfirmDialog>
  </div>
</template>
