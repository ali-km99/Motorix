<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue';
import { apiGet, apiPost } from '../../core/api/client';
import type { SetShowroomStatusRequest, ShowroomAdminItem } from '../../core/api/types';
import { formatDate } from '../../shared/utils/format';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';

const items = ref<ShowroomAdminItem[]>([]);
const loading = ref(false);
const error = ref<unknown>(null);
const filter = reactive({ city: '', verified: null as boolean | null, q: '' });

const STATUS_LABELS: Record<number, string> = {
  0: 'قيد المراجعة',
  1: 'نشط',
  2: 'موقوف',
  3: 'مرفوض',
};

const STATUS_COLORS: Record<number, string> = {
  0: 'info',
  1: 'success',
  2: 'warning',
  3: 'error',
};

const detail = ref<ShowroomAdminItem | null>(null);
const detailDialog = ref(false);
const statusDialog = ref(false);
const saving = ref(false);
const statusForm = ref<SetShowroomStatusRequest>({ status: 1, isActive: true });

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    items.value = await apiGet<ShowroomAdminItem[]>('/api/v1/platform/showrooms', {
      city: filter.city || undefined,
      verified: filter.verified ?? undefined,
      q: filter.q || undefined,
    });
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

function openDetail(shop: ShowroomAdminItem): void {
  detail.value = shop;
  detailDialog.value = true;
}

function openStatus(shop: ShowroomAdminItem): void {
  detail.value = shop;
  statusForm.value = { status: shop.status, isActive: shop.isActive };
  statusDialog.value = true;
}

async function saveStatus(): Promise<void> {
  if (!detail.value) {
    return;
  }
  saving.value = true;
  error.value = null;
  try {
    await apiPost(`/api/v1/platform/showrooms/${detail.value.tenantId}/status`, statusForm.value, true);
    statusDialog.value = false;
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
    <PageHeader title="إدارة المعارض" subtitle="حالات المعارض (نشط/موقوف/مرفوض) + التوثيق — إشراف المنصة" />

    <ErrorBanner :error="error" />

    <v-card class="mb-4">
      <v-card-text>
        <v-row dense>
          <v-col cols="12" md="3"><v-text-field v-model="filter.q" label="بحث (اسم/سلاج)" prepend-inner-icon="mdi-magnify" density="compact" hide-details @keyup.enter="load" /></v-col>
          <v-col cols="6" md="3"><v-text-field v-model="filter.city" label="المدينة" density="compact" hide-details @keyup.enter="load" /></v-col>
          <v-col cols="6" md="3">
            <v-select
              v-model="filter.verified"
              :items="[{ value: null, title: 'الكل' }, { value: true, title: 'موثّقة' }, { value: false, title: 'غير موثّقة' }]"
              label="التوثيق"
              density="compact"
              hide-details
              @update:model-value="load"
            />
          </v-col>
          <v-col cols="6" md="2" class="d-flex align-center">
            <v-btn variant="tonal" color="primary" prepend-icon="mdi-refresh" @click="load">تحديث</v-btn>
          </v-col>
        </v-row>
      </v-card-text>
    </v-card>

    <v-card>
      <v-card-text>
        <v-data-table
          :headers="[
            { title: 'المعرض', key: 'name', sortable: false },
            { title: 'المدينة', key: 'city', sortable: false },
            { title: 'الحالة', key: 'status', sortable: false },
            { title: 'نشط', key: 'isActive', sortable: false },
            { title: 'التوثيق', key: 'verificationStatus', sortable: false },
            { title: 'التقييم', key: 'averageRating', sortable: false },
            { title: 'أُنشئ', key: 'createdAt', sortable: false },
            { title: '', key: 'actions', sortable: false, align: 'end' },
          ]"
          :items="items"
          :loading="loading"
          item-value="tenantId"
          hover
        >
          <template #item.name="{ item }">
            <div class="font-weight-medium">{{ item.name }}</div>
            <div class="text-caption text-medium-emphasis">{{ item.slug }} · #{{ item.tenantId }}</div>
          </template>
          <template #item.status="{ item }">
            <v-chip size="small" :color="STATUS_COLORS[item.status] ?? 'default'" variant="tonal">
              {{ STATUS_LABELS[item.status] ?? item.status }}
            </v-chip>
          </template>
          <template #item.isActive="{ item }">
            <v-icon :icon="item.isActive ? 'mdi-check-circle' : 'mdi-close-circle'" :color="item.isActive ? 'success' : 'default'" />
          </template>
          <template #item.verificationStatus="{ item }">
            <v-icon v-if="item.verificationStatus === 1" icon="mdi-check-decagram" color="secondary" />
            <span v-else class="text-medium-emphasis">{{ item.verificationStatus === 2 ? 'مرفوض' : '—' }}</span>
          </template>
          <template #item.averageRating="{ item }">{{ item.averageRating }} ({{ item.reviewCount }})</template>
          <template #item.createdAt="{ item }">{{ formatDate(item.createdAt) }}</template>
          <template #item.actions="{ item }">
            <v-btn size="small" variant="text" @click="openDetail(item)">تفاصيل</v-btn>
            <v-btn size="small" variant="text" color="primary" @click="openStatus(item)">تغيير الحالة</v-btn>
          </template>
        </v-data-table>
      </v-card-text>
    </v-card>

    <!-- التفاصيل -->
    <v-dialog v-model="detailDialog" max-width="520">
      <v-card v-if="detail">
        <v-card-title>{{ detail.name }}</v-card-title>
        <v-card-text>
          <v-table density="compact">
            <tbody>
              <tr><td>السلاج</td><td class="text-start">{{ detail.slug }}</td></tr>
              <tr><td>المستأجر</td><td class="text-start">#{{ detail.tenantId }}</td></tr>
              <tr><td>المدينة</td><td class="text-start">{{ detail.city ?? '—' }}</td></tr>
              <tr><td>الهاتف</td><td class="text-start">{{ detail.phone ?? '—' }}</td></tr>
              <tr><td>البريد</td><td class="text-start">{{ detail.email ?? '—' }}</td></tr>
              <tr><td>الحالة</td><td class="text-start">{{ STATUS_LABELS[detail.status] ?? detail.status }} ({{ detail.isActive ? 'نشط' : 'معطل' }})</td></tr>
              <tr><td>التقييم</td><td class="text-start">{{ detail.averageRating }} من {{ detail.reviewCount }} مراجعة</td></tr>
              <tr><td>أُنشئ</td><td class="text-start">{{ formatDate(detail.createdAt) }}</td></tr>
            </tbody>
          </v-table>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="detailDialog = false">إغلاق</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- تغيير الحالة -->
    <v-dialog v-model="statusDialog" max-width="480">
      <v-card>
        <v-card-title>حالة المعرض — {{ detail?.name }}</v-card-title>
        <v-card-text>
          <v-select
            v-model="statusForm.status"
            :items="Object.entries(STATUS_LABELS).map(([value, title]) => ({ value: Number(value), title }))"
            label="الحالة (0–3)"
            class="mb-2"
          />
          <v-switch v-model="statusForm.isActive" label="نشط (IsActive)" color="primary" hide-details />
          <div class="text-caption text-medium-emphasis mt-2">
            تغيير الحالة يستدعي SetActiveStatus صراحةً — اضبط «نشط» بما يتوافق مع الحالة.
          </div>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="statusDialog = false">إلغاء</v-btn>
          <v-btn color="primary" :loading="saving" @click="saveStatus">حفظ</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
