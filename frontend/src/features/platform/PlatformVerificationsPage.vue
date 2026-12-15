<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiGet, apiPost } from '../../core/api/client';
import type { VerificationRequestDto } from '../../core/api/types';
import { formatDateTime } from '../../shared/utils/format';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';
import ConfirmDialog from '../../shared/components/ConfirmDialog.vue';

const items = ref<VerificationRequestDto[]>([]);
const loading = ref(false);
const error = ref<unknown>(null);

const approveTarget = ref<VerificationRequestDto | null>(null);
const rejectTarget = ref<VerificationRequestDto | null>(null);
const rejectReason = ref('');
const saving = ref(false);

const STATUS_LABELS: Record<number, string> = {
  0: 'قيد المراجعة',
  1: 'مقبول',
  2: 'مرفوض',
};

const STATUS_COLORS: Record<number, string> = {
  0: 'warning',
  1: 'success',
  2: 'error',
};

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    items.value = await apiGet<VerificationRequestDto[]>('/api/v1/platform/verifications');
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

async function approve(): Promise<void> {
  if (!approveTarget.value) {
    return;
  }
  saving.value = true;
  error.value = null;
  try {
    await apiPost(`/api/v1/platform/verifications/${approveTarget.value.id}/approve`, undefined, true);
    approveTarget.value = null;
    await load();
  } catch (e) {
    error.value = e;
  } finally {
    saving.value = false;
  }
}

async function reject(): Promise<void> {
  if (!rejectTarget.value) {
    return;
  }
  saving.value = true;
  error.value = null;
  try {
    await apiPost(`/api/v1/platform/verifications/${rejectTarget.value.id}/reject`, { reason: rejectReason.value }, true);
    rejectTarget.value = null;
    rejectReason.value = '';
    await load();
  } catch (e) {
    error.value = e;
  } finally {
    saving.value = false;
  }
}

onMounted(() => void load());
</script>

<template>
  <div>
    <PageHeader title="طلبات التوثيق" subtitle="مراجعة طلبات توثيق المعارض — قبول يمنح الشارة الذهبية">
      <template #actions>
        <v-btn variant="tonal" color="primary" prepend-icon="mdi-refresh" @click="load">تحديث</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <v-card>
      <v-card-text>
        <v-data-table
          :headers="[
            { title: 'المستأجر', key: 'tenantId', sortable: false },
            { title: 'الحالة', key: 'status', sortable: false },
            { title: 'ملاحظات', key: 'notes', sortable: false },
            { title: 'أُرسل', key: 'submittedAt', sortable: false },
            { title: 'روجع', key: 'reviewedAt', sortable: false },
            { title: 'المستندات', key: 'documents', sortable: false },
            { title: '', key: 'actions', sortable: false, align: 'end' },
          ]"
          :items="items"
          :loading="loading"
          item-value="id"
          hover
        >
          <template #item.tenantId="{ item }">
            <span class="font-weight-medium">#{{ item.tenantId }}</span>
          </template>
          <template #item.status="{ item }">
            <v-chip size="small" :color="STATUS_COLORS[item.status] ?? 'default'" variant="tonal">
              {{ STATUS_LABELS[item.status] ?? item.status }}
            </v-chip>
          </template>
          <template #item.submittedAt="{ item }">{{ formatDateTime(item.submittedAt) }}</template>
          <template #item.reviewedAt="{ item }">{{ formatDateTime(item.reviewedAt) }}</template>
          <template #item.documents="{ item }">
            <v-menu v-if="item.documents.length">
              <template #activator="{ props }">
                <v-btn size="x-small" variant="text" v-bind="props">{{ item.documents.length }} مستندات</v-btn>
              </template>
              <v-list density="compact">
                <v-list-item v-for="doc in item.documents" :key="doc.id" :href="doc.fileUrl" target="_blank">
                  <v-list-item-title>{{ doc.documentType }}</v-list-item-title>
                  <v-list-item-subtitle class="text-truncate" style="max-width: 280px">{{ doc.fileUrl }}</v-list-item-subtitle>
                </v-list-item>
              </v-list>
            </v-menu>
            <span v-else class="text-medium-emphasis">—</span>
          </template>
          <template #item.actions="{ item }">
            <template v-if="item.status === 0">
              <v-btn size="small" variant="tonal" color="success" @click="approveTarget = item">قبول</v-btn>
              <v-btn size="small" variant="tonal" color="error" class="ms-1" @click="rejectTarget = item; rejectReason = ''">رفض</v-btn>
            </template>
          </template>
        </v-data-table>
      </v-card-text>
    </v-card>

    <ConfirmDialog
      :model-value="approveTarget !== null"
      title="قبول طلب التوثيق"
      :message="`تأكيد توثيق المعرض #${approveTarget?.tenantId}؟ (تُمنح الشارة الذهبية في السوق)`"
      confirm-text="قبول"
      confirm-color="success"
      :loading="saving"
      @confirm="approve"
      @update:model-value="(v: boolean) => { if (!v) approveTarget = null; }"
    />

    <ConfirmDialog
      :model-value="rejectTarget !== null"
      title="رفض طلب التوثيق"
      confirm-text="رفض"
      confirm-color="error"
      :loading="saving"
      @confirm="reject"
      @update:model-value="(v: boolean) => { if (!v) rejectTarget = null; }"
    >
      <v-textarea v-model="rejectReason" label="سبب الرفض *" rows="2" />
    </ConfirmDialog>
  </div>
</template>
