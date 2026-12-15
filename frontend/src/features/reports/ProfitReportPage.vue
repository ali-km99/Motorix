<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiGet } from '../../core/api/client';
import type { ProfitReportDto } from '../../core/api/types';
import { money, formatDate, todayIso } from '../../shared/utils/format';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';

const from = ref(new Date(new Date().getFullYear(), new Date().getMonth(), 1).toISOString().slice(0, 10));
const to = ref(todayIso());
const report = ref<ProfitReportDto | null>(null);
const loading = ref(false);
const error = ref<unknown>(null);

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    report.value = await apiGet<ProfitReportDto>('/api/v1/finance/reports/profit', { from: from.value, to: to.value });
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
    <PageHeader title="تقرير الربح" subtitle="الربح المحاسبي + «الربح المعدَّل» بعد تعديلات ما بعد البيع وفروقات العملة">
      <template #actions>
        <v-text-field v-model="from" type="date" label="من" density="compact" style="max-width: 160px" hide-details />
        <v-text-field v-model="to" type="date" label="إلى" density="compact" style="max-width: 160px" hide-details />
        <v-btn color="primary" prepend-icon="mdi-magnify" :loading="loading" @click="load">عرض</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <v-row v-if="report">
      <v-col cols="12" md="5">
        <v-card>
          <v-card-title class="text-subtitle-1">الملخص ({{ formatDate(report.from) }} — {{ formatDate(report.to) }})</v-card-title>
          <v-card-text>
            <v-table density="compact">
              <tbody>
                <tr><td>الإيراد</td><td class="text-start">{{ money(report.revenue) }}</td></tr>
                <tr><td>COGS (snapshots)</td><td class="text-start">{{ money(report.cogsSnapshots) }}</td></tr>
                <tr class="font-weight-bold"><td>الربح الإجمالي</td><td class="text-start">{{ money(report.grossProfit) }}</td></tr>
                <tr><td>تعديلات ما بعد البيع</td><td class="text-start">{{ money(report.postSaleAdjustments) }}</td></tr>
                <tr class="font-weight-bold"><td>الربح المعدَّل</td><td class="text-start">{{ money(report.adjustedProfit) }}</td></tr>
                <tr><td>فروقات العملة المحققة</td><td class="text-start">{{ money(report.realizedFx) }}</td></tr>
                <tr><td>المصروفات التشغيلية</td><td class="text-start">{{ money(report.operatingExpenses) }}</td></tr>
                <tr class="font-weight-bold text-secondary"><td>صافي الربح</td><td class="text-start">{{ money(report.netProfit) }}</td></tr>
              </tbody>
            </v-table>
          </v-card-text>
        </v-card>
      </v-col>
      <v-col cols="12" md="7">
        <v-card>
          <v-card-title class="text-subtitle-1">تفصيل المبيعات</v-card-title>
          <v-card-text>
            <v-data-table
              :headers="[
                { title: 'المستند', key: 'docNumber', sortable: false },
                { title: 'التاريخ', key: 'docDate', sortable: false },
                { title: 'السيارة', key: 'carId', sortable: false },
                { title: 'الإيراد', key: 'revenue', sortable: false },
                { title: 'COGS', key: 'cogsSnapshot', sortable: false },
                { title: 'الربح', key: 'grossProfitSnapshot', sortable: false },
                { title: 'تعديلات', key: 'postSaleAdjustments', sortable: false },
                { title: 'ربح معدَّل', key: 'adjustedProfit', sortable: false },
              ]"
              :items="report.sales"
              item-value="documentId"
              density="compact"
              hover
            >
              <template #item.docDate="{ item }">{{ formatDate(item.docDate) }}</template>
              <template #item.carId="{ item }">#{{ item.carId }}</template>
              <template #item.revenue="{ item }">{{ money(item.revenue) }}</template>
              <template #item.cogsSnapshot="{ item }">{{ money(item.cogsSnapshot) }}</template>
              <template #item.grossProfitSnapshot="{ item }">{{ money(item.grossProfitSnapshot) }}</template>
              <template #item.postSaleAdjustments="{ item }">{{ money(item.postSaleAdjustments) }}</template>
              <template #item.adjustedProfit="{ item }">{{ money(item.adjustedProfit) }}</template>
            </v-data-table>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>
  </div>
</template>
