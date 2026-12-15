<script setup lang="ts">
import { onMounted, reactive, ref } from 'vue';
import { apiGet } from '../../core/api/client';
import type { PublicShowroomItem, PagedResult } from '../../core/api/types';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';

const items = ref<PublicShowroomItem[]>([]);
const total = ref(0);
const loading = ref(false);
const error = ref<unknown>(null);
const filter = reactive({ city: '', verified: null as boolean | null, q: '', page: 1, pageSize: 12 });

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    const result = await apiGet<PagedResult<PublicShowroomItem>>('/api/v1/marketplace/showrooms', {
      city: filter.city || undefined,
      verified: filter.verified ?? undefined,
      q: filter.q || undefined,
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

onMounted(() => void load());
</script>

<template>
  <v-container class="py-8">
    <div class="text-center mb-8">
      <h1 class="text-h4 font-weight-bold mb-2">دليل المعارض</h1>
      <div class="text-medium-emphasis">معارض السيارات المسجّلة على Motorix — تصفح حسب المدينة والتوثيق</div>
    </div>

    <v-card class="mb-6">
      <v-card-text>
        <v-row dense>
          <v-col cols="12" md="4"><v-text-field v-model="filter.q" label="بحث باسم المعرض" prepend-inner-icon="mdi-magnify" density="compact" hide-details @keyup.enter="search" /></v-col>
          <v-col cols="6" md="3"><v-text-field v-model="filter.city" label="المدينة" density="compact" hide-details @keyup.enter="search" /></v-col>
          <v-col cols="6" md="3">
            <v-select
              v-model="filter.verified"
              :items="[{ value: null, title: 'الكل' }, { value: true, title: 'موثّقة فقط' }, { value: false, title: 'غير موثّقة' }]"
              label="التوثيق"
              density="compact"
              hide-details
              @update:model-value="search"
            />
          </v-col>
          <v-col cols="6" md="2" class="d-flex align-center">
            <v-btn color="primary" variant="tonal" prepend-icon="mdi-magnify" @click="search">بحث</v-btn>
          </v-col>
        </v-row>
      </v-card-text>
    </v-card>

    <ErrorBanner :error="error" />

    <v-row>
      <v-col v-for="shop in items" :key="shop.slug" cols="12" sm="6" md="4">
        <v-card :to="{ name: 'showroom-public', params: { slug: shop.slug } }" hover height="100%">
          <v-img height="140" :src="shop.logoUrl ?? undefined" cover gradient="to top, rgba(0,0,0,.6), transparent">
            <div class="pa-3 d-flex justify-end">
              <v-chip v-if="shop.verified" size="small" color="secondary" prepend-icon="mdi-check-decagram">موثّق</v-chip>
            </div>
            <template #placeholder>
              <div class="d-flex align-center justify-center fill-height bg-navy-dark">
                <v-icon icon="mdi-store" size="42" color="grey-darken-1" />
              </div>
            </template>
          </v-img>
          <v-card-item>
            <v-card-title class="text-subtitle-1 font-weight-bold">{{ shop.name }}</v-card-title>
            <v-card-subtitle>
              <v-icon icon="mdi-map-marker" size="14" /> {{ shop.city ?? '—' }}
            </v-card-subtitle>
          </v-card-item>
          <v-card-text class="pt-0">
            <v-rating
              :model-value="Number(shop.averageRating)"
              color="secondary"
              density="compact"
              half-increments
              readonly
              size="18"
            />
            <div class="text-caption text-medium-emphasis">{{ shop.reviewCount }} مراجعة</div>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>

    <div v-if="!loading && !items.length" class="text-center text-medium-emphasis py-12">لا توجد معارض مطابقة</div>

    <v-pagination
      class="mt-6"
      :model-value="filter.page"
      :length="Math.max(1, Math.ceil(total / filter.pageSize))"
      rounded="circle"
      @update:model-value="(p: number) => { filter.page = p; load(); }"
    />
  </v-container>
</template>
