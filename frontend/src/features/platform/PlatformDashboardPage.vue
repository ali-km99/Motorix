<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiGet } from '../../core/api/client';
import type { PlatformDashboardDto } from '../../core/api/types';
import { money } from '../../shared/utils/format';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';

const dashboard = ref<PlatformDashboardDto | null>(null);
const loading = ref(false);
const error = ref<unknown>(null);

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    dashboard.value = await apiGet<PlatformDashboardDto>('/api/v1/platform/dashboard');
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

const kpis = () =>
  dashboard.value
    ? [
        { title: 'المعارض (إجمالي)', value: dashboard.value.showroomsTotal, icon: 'mdi-store-outline', color: 'primary' },
        { title: 'معارض نشطة', value: dashboard.value.showroomsActive, icon: 'mdi-check-circle-outline', color: 'success' },
        { title: 'معارض موقوفة', value: dashboard.value.showroomsSuspended, icon: 'mdi-pause-circle-outline', color: 'warning' },
        { title: 'معارض مغلقة', value: dashboard.value.showroomsClosed, icon: 'mdi-close-circle-outline', color: 'error' },
        { title: 'معارض موثّقة', value: dashboard.value.showroomsVerified, icon: 'mdi-shield-check-outline', color: 'secondary' },
        { title: 'توثيقات معلقة', value: dashboard.value.verificationsPending, icon: 'mdi-shield-alert-outline', color: 'warning' },
        { title: 'اشتراكات نشطة', value: dashboard.value.activeSubscriptions, icon: 'mdi-account-multiple-outline', color: 'primary' },
        { title: 'الإيراد', value: money(dashboard.value.revenueTotal), icon: 'mdi-cash-multiple', color: 'success' },
        { title: 'فواتير غير مدفوعة', value: `${dashboard.value.invoicesUnpaidCount} (${money(dashboard.value.invoicesUnpaidAmount)})`, icon: 'mdi-receipt-text-outline', color: 'error' },
        { title: 'بلاغات (مفتوح/إجمالي)', value: `${dashboard.value.reportsOpen}/${dashboard.value.reportsTotal}`, icon: 'mdi-alert-outline', color: 'warning' },
        { title: 'سيارات منشورة', value: dashboard.value.publishedCars, icon: 'mdi-car-multiple', color: 'primary' },
      ]
    : [];

onMounted(() => void load());
</script>

<template>
  <div>
    <PageHeader title="لوحة مؤشرات المنصة" subtitle="المعارض والاشتراكات والفواتير والسوق — نظرة شاملة">
      <template #actions>
        <v-btn variant="tonal" color="primary" prepend-icon="mdi-refresh" :loading="loading" @click="load">تحديث</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <v-row v-if="dashboard">
      <v-col v-for="kpi in kpis()" :key="kpi.title" cols="12" sm="6" md="3">
        <v-card>
          <v-card-text class="d-flex align-center ga-4">
            <v-avatar :color="kpi.color" variant="tonal" size="52">
              <v-icon :icon="kpi.icon" size="26" />
            </v-avatar>
            <div>
              <div class="text-medium-emphasis text-body-2">{{ kpi.title }}</div>
              <div class="text-h6 font-weight-bold">{{ kpi.value }}</div>
            </div>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>

    <v-row v-if="dashboard">
      <v-col cols="12" md="6">
        <v-card>
          <v-card-title class="text-subtitle-1">الاشتراكات حسب الخطة</v-card-title>
          <v-card-text>
            <v-table density="compact">
              <thead>
                <tr><th>الخطة</th><th>العدد</th></tr>
              </thead>
              <tbody>
                <tr v-for="plan in dashboard.subscriptionsByPlan" :key="plan.planCode">
                  <td>{{ plan.planName }} ({{ plan.planCode }})</td>
                  <td>{{ plan.count }}</td>
                </tr>
                <tr v-if="!dashboard.subscriptionsByPlan.length">
                  <td colspan="2" class="text-medium-emphasis">لا اشتراكات نشطة</td>
                </tr>
              </tbody>
            </v-table>
          </v-card-text>
        </v-card>
      </v-col>

      <v-col cols="12" md="6">
        <v-card>
          <v-card-title class="text-subtitle-1">إحصاءات السوق</v-card-title>
          <v-card-text>
            <v-table density="compact">
              <tbody>
                <tr><td>روابط المشاركة</td><td class="text-start">{{ dashboard.market.shareLinks }}</td></tr>
                <tr><td>مشاهدات المشاركات</td><td class="text-start">{{ dashboard.market.shareViews }}</td></tr>
                <tr><td>مشاهدات الإعلانات</td><td class="text-start">{{ dashboard.market.eventsViews }}</td></tr>
                <tr><td>اتصالات</td><td class="text-start">{{ dashboard.market.eventsContacts }}</td></tr>
                <tr><td>ضغطات واتساب</td><td class="text-start">{{ dashboard.market.eventsWhatsapp }}</td></tr>
                <tr><td>المراجعات (عدد/متوسط)</td><td class="text-start">{{ dashboard.market.reviewsCount }} / {{ dashboard.market.reviewsAverage }}</td></tr>
                <tr><td>البلاغات (مفتوح/إجمالي)</td><td class="text-start">{{ dashboard.market.reportsOpen }} / {{ dashboard.market.reportsTotal }}</td></tr>
                <tr><td>توثيقات معلقة</td><td class="text-start">{{ dashboard.market.verificationsPending }}</td></tr>
              </tbody>
            </v-table>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>
  </div>
</template>
