<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue';
import { apiGet } from '../../core/api/client';
import type { PublicCarItem, PagedResult } from '../../core/api/types';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PublicCarCard from './PublicCarCard.vue';

const featured = ref<PublicCarItem[]>([]);
const items = ref<PublicCarItem[]>([]);
const total = ref(0);
const loading = ref(false);
const error = ref<unknown>(null);

const filter = reactive({
  q: '',
  brand: '',
  model: '',
  yearFrom: null as number | null,
  yearTo: null as number | null,
  priceFrom: null as number | null,
  priceTo: null as number | null,
  city: '',
  fuel: '',
  transmission: '',
  bodyType: '',
  sort: '',
  page: 1,
  pageSize: 12,
});

const SORT_OPTIONS = [
  { value: '', title: 'الأحدث' },
  { value: 'price_asc', title: 'السعر: الأقل أولاً' },
  { value: 'price_desc', title: 'السعر: الأعلى أولاً' },
  { value: 'year_desc', title: 'السنة: الأحدث أولاً' },
  { value: 'views_desc', title: 'الأكثر مشاهدة' },
];

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    const result = await apiGet<PagedResult<PublicCarItem>>('/api/v1/marketplace/cars', {
      q: filter.q || undefined,
      brand: filter.brand || undefined,
      model: filter.model || undefined,
      yearFrom: filter.yearFrom ?? undefined,
      yearTo: filter.yearTo ?? undefined,
      priceFrom: filter.priceFrom ?? undefined,
      priceTo: filter.priceTo ?? undefined,
      city: filter.city || undefined,
      fuel: filter.fuel || undefined,
      transmission: filter.transmission || undefined,
      bodyType: filter.bodyType || undefined,
      sort: filter.sort || undefined,
      page: filter.page,
      pageSize: filter.pageSize,
    });
    items.value = result.items;
    total.value = result.totalCount;
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

function search(): void {
  filter.page = 1;
  void load();
}

function onPageChange(options: { page: number; itemsPerPage: number }): void {
  filter.page = options.page;
  filter.pageSize = options.itemsPerPage;
  void load();
}

onMounted(async () => {
  void load();
  try {
    featured.value = await apiGet<PublicCarItem[]>('/api/v1/marketplace/featured', { count: 8 });
  } catch {
    // قسم المميزة اختياري — لا نعرض خطأ.
  }
});
</script>

<template>
  <v-container class="py-8">
    <!-- البطل -->
    <v-sheet rounded="xl" class="pa-8 mb-8" color="navy-dark">
      <div class="text-center">
        <h1 class="text-h4 font-weight-bold mb-2">سوق السيارات — <span class="gold-text">Motorix</span></h1>
        <div class="text-medium-emphasis mb-6">ابحث عن سيارتك من معارض موثوقة — بالصور والأسعار والمواصفات</div>
      </div>
      <v-row dense justify="center">
        <v-col cols="12" md="4">
          <v-text-field v-model="filter.q" label="بحث (ماركة/موديل/مواصفات)" prepend-inner-icon="mdi-magnify" bg-color="surface" @keyup.enter="search" />
        </v-col>
        <v-col cols="6" md="2">
          <v-text-field v-model="filter.brand" label="الماركة" bg-color="surface" @keyup.enter="search" />
        </v-col>
        <v-col cols="6" md="2">
          <v-select v-model="filter.sort" :items="SORT_OPTIONS" label="الترتيب" bg-color="surface" @update:model-value="search" />
        </v-col>
        <v-col cols="6" md="2" class="d-flex align-center">
          <v-btn color="secondary" size="large" prepend-icon="mdi-magnify" @click="search">بحث</v-btn>
        </v-col>
      </v-row>
    </v-sheet>

    <!-- المميزة -->
    <div v-if="featured.length" class="mb-8">
      <div class="d-flex align-center mb-3">
        <v-icon icon="mdi-star" color="secondary" class="me-2" />
        <h2 class="text-h6 font-weight-bold">سيارات مميزة</h2>
      </div>
      <v-row>
        <v-col v-for="car in featured" :key="car.slug" cols="12" sm="6" md="3">
          <PublicCarCard :car="car" />
        </v-col>
      </v-row>
    </div>

    <!-- الفلاتر المتقدمة -->
    <v-expansion-panels class="mb-4" variant="accordion">
      <v-expansion-panel title="فلاتر متقدمة">
        <v-expansion-panel-text>
          <v-row dense>
            <v-col cols="6" md="2"><v-text-field v-model="filter.model" label="الموديل" density="compact" hide-details /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model="filter.city" label="المدينة" density="compact" hide-details /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model.number="filter.yearFrom" type="number" label="سنة من" density="compact" hide-details /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model.number="filter.yearTo" type="number" label="سنة إلى" density="compact" hide-details /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model.number="filter.priceFrom" type="number" label="سعر من" density="compact" hide-details /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model.number="filter.priceTo" type="number" label="سعر إلى" density="compact" hide-details /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model="filter.fuel" label="الوقود" density="compact" hide-details /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model="filter.transmission" label="ناقل الحركة" density="compact" hide-details /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model="filter.bodyType" label="الهيكل" density="compact" hide-details /></v-col>
            <v-col cols="6" md="2" class="d-flex align-center">
              <v-btn variant="tonal" color="primary" @click="search">تطبيق</v-btn>
            </v-col>
          </v-row>
        </v-expansion-panel-text>
      </v-expansion-panel>
    </v-expansion-panels>

    <ErrorBanner :error="error" />

    <!-- النتائج -->
    <div class="text-medium-emphasis text-body-2 mb-3">{{ total }} سيارة متاحة</div>
    <v-row>
      <v-col v-for="car in items" :key="car.slug" cols="12" sm="6" md="4" lg="3">
        <PublicCarCard :car="car" />
      </v-col>
    </v-row>
    <div v-if="!loading && !items.length" class="text-center text-medium-emphasis py-12">
      لا توجد نتائج مطابقة — جرّب توسيع البحث
    </div>

    <v-pagination
      class="mt-6"
      :model-value="filter.page"
      :length="Math.max(1, Math.ceil(total / filter.pageSize))"
      rounded="circle"
      @update:model-value="(p: number) => { filter.page = p; load(); }"
    />
  </v-container>
</template>
