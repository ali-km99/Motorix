<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiGet } from '../../core/api/client';
import type { ProfitReportDto } from '../../core/api/types';
import { useAuthStore } from '../../core/auth/store';
import { money, formatDate, todayIso } from '../../shared/utils/format';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';

const auth = useAuthStore();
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

const kpis = () =>
  report.value
    ? [
        { title: 'الإيراد', value: report.value.revenue, icon: 'mdi-cash-plus', color: 'success' },
        { title: 'الربح الإجمالي', value: report.value.grossProfit, icon: 'mdi-chart-areaspline', color: 'primary' },
        { title: 'المصروفات التشغيلية', value: report.value.operatingExpenses, icon: 'mdi-cash-minus', color: 'warning' },
        { title: 'صافي الربح', value: report.value.netProfit, icon: 'mdi-trophy-outline', color: 'secondary' },
      ]
    : [];

onMounted(() => void load());
</script>

<template>
  <div>
    <PageHeader title="لوحة أرباح المعرض" subtitle="مؤشرات الربحية والتقارير المختصرة (تقرير الربح المالي)">
      <template #actions>
        <v-text-field v-model="from" type="date" label="من" density="compact" style="max-width: 160px" hide-details />
        <v-text-field v-model="to" type="date" label="إلى" density="compact" style="max-width: 160px" hide-details />
        <v-btn color="primary" prepend-icon="mdi-refresh" :loading="loading" @click="load">تحديث</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <v-row v-if="report" class="mb-2">
      <v-col v-for="kpi in kpis()" :key="kpi.title" cols="12" sm="6" lg="3">
        <v-card>
          <v-card-text class="d-flex align-center ga-4">
            <v-avatar :color="kpi.color" variant="tonal" size="52">
              <v-icon :icon="kpi.icon" size="26" />
            </v-avatar>
            <div>
              <div class="text-medium-emphasis text-body-2">{{ kpi.title }}</div>
              <div class="text-h6 font-weight-bold">{{ money(kpi.value, auth.functionalCurrency) }}</div>
            </div>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>

    <v-row v-if="report">
      <v-col cols="12" md="4">
        <v-card>
          <v-card-title class="text-subtitle-1">تفاصيل الأرباح</v-card-title>
          <v-card-text>
            <v-table density="compact">
              <tbody>
                <tr><td>الإيراد</td><td class="text-start">{{ money(report.revenue) }}</td></tr>
                <tr><td>COGS (snapshots)</td><td class="text-start">{{ money(report.cogsSnapshots) }}</td></tr>
                <tr><td>الربح الإجمالي</td><td class="text-start font-weight-bold">{{ money(report.grossProfit) }}</td></tr>
                <tr><td>تعديلات ما بعد البيع</td><td class="text-start">{{ money(report.postSaleAdjustments) }}</td></tr>
                <tr><td>الربح المعدَّل</td><td class="text-start">{{ money(report.adjustedProfit) }}</td></tr>
                <tr><td>فروقات العملة المحققة</td><td class="text-start">{{ money(report.realizedFx) }}</td></tr>
                <tr><td>المصروفات التشغيلية</td><td class="text-start">{{ money(report.operatingExpenses) }}</td></tr>
                <tr class="font-weight-bold"><td>صافي الربح</td><td class="text-start">{{ money(report.netProfit) }}</td></tr>
              </tbody>
            </v-table>
          </v-card-text>
        </v-card>
      </v-col>

      <v-col cols="12" md="8">
        <v-card>
          <v-card-title class="text-subtitle-1">المبيعات في الفترة ({{ formatDate(report.from) }} — {{ formatDate(report.to) }})</v-card-title>
          <v-data-table
            :headers="[
              { title: 'المستند', key: 'docNumber', sortable: false },
              { title: 'التاريخ', key: 'docDate', sortable: false },
              { title: 'الإيراد', key: 'revenue', sortable: false },
              { title: 'COGS', key: 'cogsSnapshot', sortable: false },
              { title: 'الربح', key: 'grossProfitSnapshot', sortable: false },
              { title: 'ربح معدَّل', key: 'adjustedProfit', sortable: false },
            ]"
            :items="report.sales"
            item-value="documentId"
            density="compact"
            hover
          >
            <template #item.docDate="{ item }">{{ formatDate(item.docDate) }}</template>
            <template #item.revenue="{ item }">{{ money(item.revenue) }}</template>
            <template #item.cogsSnapshot="{ item }">{{ money(item.cogsSnapshot) }}</template>
            <template #item.grossProfitSnapshot="{ item }">{{ money(item.grossProfitSnapshot) }}</template>
            <template #item.adjustedProfit="{ item }">{{ money(item.adjustedProfit) }}</template>
          </v-data-table>
        </v-card>
      </v-col>
    </v-row>
  </div>
</template>
