<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiGet } from '../../core/api/client';
import type { CarCostReportDto, CarDto, PagedResult } from '../../core/api/types';
import { useAuthStore } from '../../core/auth/store';
import { money } from '../../shared/utils/format';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';

const auth = useAuthStore();
const cars = ref<CarDto[]>([]);
const carId = ref<number | null>(null);
const report = ref<CarCostReportDto | null>(null);
const loading = ref(false);
const error = ref<unknown>(null);

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    const page = await apiGet<PagedResult<CarDto>>('/api/v1/cars', { page: 1, pageSize: 50 });
    cars.value = page.items;
    if (carId.value) {
      report.value = await apiGet<CarCostReportDto>(`/api/v1/finance/cars/${carId.value}/cost`);
    }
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
    <PageHeader title="تكلفة السيارة" subtitle="الرقمان: التكلفة المحاسبية (Landed) والتكلفة النقدية الفعلية + جسر فروقات العملة (OD-4)" />

    <ErrorBanner :error="error" />

    <v-card class="mb-4">
      <v-card-text>
        <v-row dense>
          <v-col cols="12" md="5">
            <v-select
              v-model="carId"
              :items="cars.map((c) => ({ value: c.id, title: `#${c.id} ${c.brand} ${c.model} ${c.year}` }))"
              label="اختر السيارة"
            />
          </v-col>
          <v-col cols="6" md="2" class="d-flex align-center">
            <v-btn color="primary" prepend-icon="mdi-calculator" :loading="loading" :disabled="!carId" @click="load">احتساب</v-btn>
          </v-col>
        </v-row>
      </v-card-text>
    </v-card>

    <v-row v-if="report">
      <v-col cols="12" md="6">
        <v-card>
          <v-card-title class="text-subtitle-1">ملخص التكلفة</v-card-title>
          <v-card-text>
            <v-table density="compact">
              <tbody>
                <tr class="font-weight-bold"><td>التكلفة المحاسبية (Landed Cost)</td><td class="text-start">{{ money(report.landedCost) }}</td></tr>
                <tr class="font-weight-bold"><td>التكلفة النقدية الفعلية</td><td class="text-start">{{ money(report.actualCashCost) }}</td></tr>
                <tr><td>جسر فروقات العملة (fxBridge)</td><td class="text-start">{{ money(report.fxBridge) }}</td></tr>
                <tr><td>تكلفة نقدية موزعة</td><td class="text-start">{{ money(report.allocatedCashCost) }}</td></tr>
                <tr><td>تكلفة MWA المستهلكة</td><td class="text-start">{{ money(report.mwaConsumedCost) }}</td></tr>
                <tr><td>التزامات غير مدفوعة</td><td class="text-start">{{ money(report.unpaidFunctional) }}</td></tr>
              </tbody>
            </v-table>
          </v-card-text>
        </v-card>
      </v-col>
      <v-col cols="12" md="6">
        <v-card>
          <v-card-title class="text-subtitle-1">المكوّنات</v-card-title>
          <v-card-text>
            <v-data-table
              :headers="[
                { title: 'النوع', key: 'componentType', sortable: false },
                { title: 'المبلغ (وظيفي)', key: 'functionalAmount', sortable: false },
                { title: 'المستند المصدر', key: 'sourceDocumentId', sortable: false },
              ]"
              :items="report.components"
              item-value="id"
              density="compact"
            >
              <template #item.functionalAmount="{ item }">{{ money(item.functionalAmount) }}</template>
              <template #item.sourceDocumentId="{ item }">{{ item.sourceDocumentId ? `#${item.sourceDocumentId}` : '—' }}</template>
            </v-data-table>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>
  </div>
</template>
