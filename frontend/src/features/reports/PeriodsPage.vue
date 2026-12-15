<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiGet, apiPost } from '../../core/api/client';
import type { PeriodDto } from '../../core/api/types';
import { useAuthStore } from '../../core/auth/store';
import { formatDateTime } from '../../shared/utils/format';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';
import ConfirmDialog from '../../shared/components/ConfirmDialog.vue';

const auth = useAuthStore();
const items = ref<PeriodDto[]>([]);
const loading = ref(false);
const error = ref<unknown>(null);
const closeTarget = ref<PeriodDto | null>(null);
const saving = ref(false);

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    items.value = await apiGet<PeriodDto[]>('/api/v1/finance/periods');
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

async function applyClose(): Promise<void> {
  if (!closeTarget.value) {
    return;
  }
  saving.value = true;
  error.value = null;
  try {
    await apiPost(`/api/v1/finance/periods/${closeTarget.value.periodKey}/close`, undefined, true);
    closeTarget.value = null;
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
    <PageHeader title="الفترات المحاسبية" subtitle="الإقفال يتطلب صلاحية PeriodClose حصراً — لا إقفال مزدوج (409)">
      <template #actions>
        <v-btn variant="tonal" color="primary" prepend-icon="mdi-refresh" @click="load">تحديث</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <v-card>
      <v-card-text>
        <v-data-table
          :headers="[
            { title: 'الفترة', key: 'periodKey', sortable: false },
            { title: 'الحالة', key: 'status', sortable: false },
            { title: 'الفتح', key: 'openedAt', sortable: false },
            { title: 'الإقفال', key: 'closedAt', sortable: false },
            { title: '', key: 'actions', sortable: false, align: 'end' },
          ]"
          :items="items"
          :loading="loading"
          item-value="id"
          hover
        >
          <template #item.status="{ item }">
            <v-chip size="small" :color="item.status === 0 ? 'success' : 'default'" variant="tonal">
              {{ item.status === 0 ? 'مفتوحة' : 'مغلقة' }}
            </v-chip>
          </template>
          <template #item.openedAt="{ item }">{{ formatDateTime(item.openedAt) }}</template>
          <template #item.closedAt="{ item }">{{ formatDateTime(item.closedAt) }}</template>
          <template #item.actions="{ item }">
            <v-btn v-if="item.status === 0 && auth.can('PeriodClose')" size="small" color="warning" variant="tonal" @click="closeTarget = item">
              إقفال
            </v-btn>
          </template>
        </v-data-table>
      </v-card-text>
    </v-card>

    <ConfirmDialog
      :model-value="closeTarget !== null"
      title="إقفال الفترة المحاسبية"
      :message="`تأكيد إقفال الفترة «${closeTarget?.periodKey}»؟ (لا يمكن الترحيل فيها بعده — ولا إقفال مزدوج)`"
      confirm-text="إقفال"
      confirm-color="warning"
      :loading="saving"
      @confirm="applyClose"
      @update:model-value="(v: boolean) => { if (!v) closeTarget = null; }"
    />
  </div>
</template>
