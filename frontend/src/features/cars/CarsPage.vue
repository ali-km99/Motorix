<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { useRouter } from 'vue-router';
import { apiGet } from '../../core/api/client';
import type { CarDto, PagedResult } from '../../core/api/types';
import { useAuthStore } from '../../core/auth/store';
import { money, formatDate } from '../../shared/utils/format';
import { LISTING_STATUS } from '../../shared/utils/labels';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';

const auth = useAuthStore();
const router = useRouter();
const items = ref<CarDto[]>([]);
const total = ref(0);
const loading = ref(false);
const error = ref<unknown>(null);
const search = ref<string | null>(null);
const listingStatus = ref<number | null>(null);
const page = ref(1);
const pageSize = ref(20);

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    const result = await apiGet<PagedResult<CarDto>>('/api/v1/cars', {
      page: page.value,
      pageSize: pageSize.value,
      search: search.value ?? undefined,
      listingStatus: listingStatus.value ?? undefined,
    });
    items.value = result.items;
    total.value = result.totalCount;
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

function onOptions(options: { page: number; itemsPerPage: number }): void {
  page.value = options.page;
  pageSize.value = options.itemsPerPage;
  void load();
}

onMounted(() => void load());
</script>

<template>
  <div>
    <PageHeader title="السيارات" subtitle="مخزون المعرض — الإعلان والنشر والتفاصيل">
      <template #actions>
        <v-btn v-if="auth.can('CarsCreate')" color="primary" prepend-icon="mdi-plus" :to="{ name: 'car-new' }">سيارة جديدة</v-btn>
      </template>
    </PageHeader>

    <v-card>
      <v-card-text class="pb-0">
        <v-row dense>
          <v-col cols="12" md="4">
            <v-text-field
              v-model="search"
              label="بحث (ماركة/موديل/VIN/سلاج)"
              prepend-inner-icon="mdi-magnify"
              density="compact"
              clearable
              @keyup.enter="load"
            />
          </v-col>
          <v-col cols="6" md="3">
            <v-select
              v-model="listingStatus"
              :items="Object.entries(LISTING_STATUS).map(([value, title]) => ({ value: Number(value), title }))"
              label="حالة النشر"
              density="compact"
              clearable
              @update:model-value="load"
            />
          </v-col>
          <v-col cols="6" md="2" class="d-flex align-center">
            <v-btn variant="tonal" color="primary" prepend-icon="mdi-refresh" @click="load">تحديث</v-btn>
          </v-col>
        </v-row>
      </v-card-text>

      <v-card-text>
        <ErrorBanner :error="error" />
        <v-data-table-server
          :headers="[
            { title: 'الماركة/الموديل', key: 'brand', sortable: false },
            { title: 'السنة', key: 'year', sortable: false },
            { title: 'اللون', key: 'exteriorColor', sortable: false },
            { title: 'سعر البيع', key: 'sellingPrice', sortable: false },
            { title: 'الحالة', key: 'listingStatus', sortable: false },
            { title: 'تاريخ النشر', key: 'publishedAt', sortable: false },
            { title: '', key: 'actions', sortable: false, align: 'end' },
          ]"
          :items="items"
          :items-length="total"
          :loading="loading"
          :items-per-page="pageSize"
          :page="page"
          item-value="id"
          hover
          @update:options="onOptions"
        >
          <template #item.brand="{ item }">
            <div class="font-weight-medium">{{ item.brand }} {{ item.model }}</div>
            <div class="text-caption text-medium-emphasis">{{ item.slug }}</div>
          </template>
          <template #item.sellingPrice="{ item }">
            {{ money(item.sellingPrice, item.listingCurrencyCode) }}
          </template>
          <template #item.listingStatus="{ item }">
            <v-chip size="small" :color="item.listingStatus === 1 ? 'success' : item.listingStatus === 2 ? 'warning' : 'default'" variant="tonal">
              {{ LISTING_STATUS[item.listingStatus] ?? item.listingStatus }}
            </v-chip>
          </template>
          <template #item.publishedAt="{ item }">{{ formatDate(item.publishedAt) }}</template>
          <template #item.actions="{ item }">
            <v-btn size="small" variant="text" color="primary" prepend-icon="mdi-pencil" :to="{ name: 'car-detail', params: { id: item.id } }">
              عرض/تعديل
            </v-btn>
          </template>
        </v-data-table-server>
      </v-card-text>
    </v-card>
  </div>
</template>
