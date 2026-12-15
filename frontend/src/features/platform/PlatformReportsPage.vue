<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiGet, apiPost } from '../../core/api/client';
import type { ReportDto } from '../../core/api/types';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';

const items = ref<ReportDto[]>([]);
const loading = ref(false);
const error = ref<unknown>(null);
const statusFilter = ref<number | null>(null);

const detail = ref<ReportDto | null>(null);
const detailDialog = ref(false);
const saving = ref(false);
const handleForm = ref({ action: '', resolutionNotes: '' });

const REASON_LABELS: Record<number, string> = {
  0: 'معلومات مضللة',
  1: 'سعر غير حقيقي',
  2: 'سيارة مباعة/غير متاحة',
  3: 'محتوى غير لائق',
  4: 'أخرى',
};

const STATUS_LABELS: Record<number, string> = {
  0: 'مفتوح',
  1: 'قيد المعالجة',
  2: 'مغلق',
};

const STATUS_COLORS: Record<number, string> = {
  0: 'error',
  1: 'warning',
  2: 'success',
};

const ACTION_OPTIONS = [
  { value: 'dismiss', title: 'إغلاق بلا إجراء' },
  { value: 'warn', title: 'تحذير المعرض' },
  { value: 'unpublish', title: 'إخفاء الإعلان' },
  { value: 'close', title: 'إغلاق البلاغ' },
];

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    items.value = await apiGet<ReportDto[]>('/api/v1/platform/reports', {
      status: statusFilter.value ?? undefined,
    });
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

function openHandle(report: ReportDto): void {
  detail.value = report;
  handleForm.value = { action: 'close', resolutionNotes: '' };
  detailDialog.value = true;
}

async function handle(): Promise<void> {
  if (!detail.value) {
    return;
  }
  saving.value = true;
  error.value = null;
  try {
    await apiPost(`/api/v1/platform/reports/${detail.value.id}/handle`, handleForm.value, true);
    detailDialog.value = false;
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
    <PageHeader title="البلاغات" subtitle="بلاغات السوق عن الإعلانات — معالجة وإغلاق">
      <template #actions>
        <v-select
          v-model="statusFilter"
          :items="[{ value: null, title: 'كل الحالات' }, ...Object.entries(STATUS_LABELS).map(([value, title]) => ({ value: Number(value), title }))]"
          label="الحالة"
          density="compact"
          style="max-width: 180px"
          hide-details
          @update:model-value="load"
        />
        <v-btn variant="tonal" color="primary" prepend-icon="mdi-refresh" @click="load">تحديث</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <v-card>
      <v-card-text>
        <v-data-table
          :headers="[
            { title: 'الإعلان', key: 'carId', sortable: false },
            { title: 'المعرض', key: 'tenantId', sortable: false },
            { title: 'السبب', key: 'reason', sortable: false },
            { title: 'التفاصيل', key: 'details', sortable: false },
            { title: 'الحالة', key: 'status', sortable: false },
            { title: 'المُبلِّغ', key: 'reporterPhone', sortable: false },
            { title: '', key: 'actions', sortable: false, align: 'end' },
          ]"
          :items="items"
          :loading="loading"
          item-value="id"
          hover
        >
          <template #item.carId="{ item }">
            <span class="font-weight-medium">#{{ item.carId }}</span>
          </template>
          <template #item.tenantId="{ item }">#{{ item.tenantId }}</template>
          <template #item.reason="{ item }">{{ REASON_LABELS[item.reason] ?? item.reason }}</template>
          <template #item.details="{ item }">
            <span class="text-truncate d-inline-block" style="max-width: 220px">{{ item.details ?? '—' }}</span>
          </template>
          <template #item.status="{ item }">
            <v-chip size="small" :color="STATUS_COLORS[item.status] ?? 'default'" variant="tonal">
              {{ STATUS_LABELS[item.status] ?? item.status }}
            </v-chip>
          </template>
          <template #item.reporterPhone="{ item }">{{ item.reporterPhone ?? item.reporterEmail ?? '—' }}</template>
          <template #item.actions="{ item }">
            <v-btn v-if="item.status !== 2" size="small" variant="text" color="primary" @click="openHandle(item)">معالجة</v-btn>
          </template>
        </v-data-table>
      </v-card-text>
    </v-card>

    <!-- معالجة البلاغ -->
    <v-dialog v-model="detailDialog" max-width="520">
      <v-card v-if="detail">
        <v-card-title>معالجة البلاغ #{{ detail.id }}</v-card-title>
        <v-card-text>
          <v-table density="compact" class="mb-3">
            <tbody>
              <tr><td>الإعلان</td><td class="text-start">#{{ detail.carId }}</td></tr>
              <tr><td>السبب</td><td class="text-start">{{ REASON_LABELS[detail.reason] ?? detail.reason }}</td></tr>
              <tr><td>التفاصيل</td><td class="text-start">{{ detail.details ?? '—' }}</td></tr>
              <tr><td>المُبلِّغ</td><td class="text-start">{{ detail.reporterPhone ?? '—' }} {{ detail.reporterEmail ?? '' }}</td></tr>
            </tbody>
          </v-table>
          <v-select v-model="handleForm.action" :items="ACTION_OPTIONS" label="الإجراء *" class="mb-2" />
          <v-textarea v-model="handleForm.resolutionNotes" label="ملاحظات المعالجة" rows="2" />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="detailDialog = false">إلغاء</v-btn>
          <v-btn color="primary" :loading="saving" @click="handle">تنفيذ</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
