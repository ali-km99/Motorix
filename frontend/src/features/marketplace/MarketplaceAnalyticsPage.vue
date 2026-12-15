<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiGet } from '../../core/api/client';
import type { MarketplaceStatsDto } from '../../core/api/types';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';

const stats = ref<MarketplaceStatsDto | null>(null);
const loading = ref(false);
const error = ref<unknown>(null);

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    stats.value = await apiGet<MarketplaceStatsDto>('/api/v1/analytics/marketplace');
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

const cards = () =>
  stats.value
    ? [
        { title: 'المشاهدات', value: stats.value.views, icon: 'mdi-eye-outline', color: 'primary' },
        { title: 'اتصالات', value: stats.value.contacts, icon: 'mdi-phone-outline', color: 'success' },
        { title: 'ضغطات واتساب', value: stats.value.whatsappClicks, icon: 'mdi-whatsapp', color: 'success' },
        { title: 'مشاهدات المشاركات', value: stats.value.shareViews, icon: 'mdi-share-variant-outline', color: 'info' },
        { title: 'المراجعات', value: stats.value.reviewsCount, icon: 'mdi-comment-text-outline', color: 'secondary' },
        { title: 'متوسط التقييم', value: stats.value.averageRating, icon: 'mdi-star-outline', color: 'secondary' },
        { title: 'البلاغات (إجمالي)', value: stats.value.reportsTotal, icon: 'mdi-alert-outline', color: 'warning' },
        { title: 'البلاغات (مفتوحة)', value: stats.value.reportsOpen, icon: 'mdi-alert-circle-outline', color: 'error' },
      ]
    : [];

onMounted(() => void load());
</script>

<template>
  <div>
    <PageHeader
      title="تحليلات السوق"
      subtitle="أداء إعلاناتك في السوق — مشاهدات وتواصل ومراجعات"
    >
      <template #actions>
        <v-btn variant="tonal" color="primary" prepend-icon="mdi-refresh" :loading="loading" @click="load">تحديث</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <v-row v-if="stats">
      <v-col v-for="card in cards()" :key="card.title" cols="12" sm="6" md="3">
        <v-card>
          <v-card-text class="d-flex align-center ga-4">
            <v-avatar :color="card.color" variant="tonal" size="52">
              <v-icon :icon="card.icon" size="26" />
            </v-avatar>
            <div>
              <div class="text-medium-emphasis text-body-2">{{ card.title }}</div>
              <div class="text-h6 font-weight-bold">{{ card.value }}</div>
            </div>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>
  </div>
</template>
