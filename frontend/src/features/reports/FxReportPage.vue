<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiGet } from '../../core/api/client';
import type { FxReportDto } from '../../core/api/types';
import { money, formatDate, todayIso } from '../../shared/utils/format';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';

const from = ref(new Date(new Date().getFullYear(), new Date().getMonth(), 1).toISOString().slice(0, 10));
const to = ref(todayIso());
const report = ref<FxReportDto | null>(null);
const loading = ref(false);
const error = ref<unknown>(null);

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    report.value = await apiGet<FxReportDto>('/api/v1/finance/reports/fx', { from: from.value, to: to.value });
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
    <PageHeader title="فروقات العملة" subtitle="الفروقات المحققة وغير المحققة (P&L — السياسة P-1)">
      <template #actions>
        <v-text-field v-model="from" type="date" label="من" density="compact" style="max-width: 160px" hide-details />
        <v-text-field v-model="to" type="date" label="إلى" density="compact" style="max-width: 160px" hide-details />
        <v-btn color="primary" prepend-icon="mdi-magnify" :loading="loading" @click="load">عرض</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <v-row v-if="report">
      <v-col cols="12" md="4">
        <v-card>
          <v-card-text>
            <div class="text-medium-emphasis text-body-2">فروقات محققة</div>
            <div class="text-h5 font-weight-bold">{{ money(report.realizedFx) }}</div>
          </v-card-text>
        </v-card>
      </v-col>
      <v-col cols="12" md="4">
        <v-card>
          <v-card-text>
            <div class="text-medium-emphasis text-body-2">فروقات غير محققة</div>
            <div class="text-h5 font-weight-bold">{{ money(report.unrealizedFx) }}</div>
          </v-card-text>
        </v-card>
      </v-col>
      <v-col cols="12" md="4">
        <v-card>
          <v-card-text>
            <div class="text-medium-emphasis text-body-2">الفترة</div>
            <div class="text-body-1 font-weight-medium">{{ formatDate(report.from) }} — {{ formatDate(report.to) }}</div>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>
  </div>
</template>
