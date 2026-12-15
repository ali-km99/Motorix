<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiGet, apiPost } from '../../core/api/client';
import type { PlanDto, SubscriptionDto } from '../../core/api/types';
import { formatDateTime } from '../../shared/utils/format';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';
import ConfirmDialog from '../../shared/components/ConfirmDialog.vue';

const plans = ref<PlanDto[]>([]);
const tenantId = ref<number | null>(null);
const subscription = ref<SubscriptionDto | null>(null);
const loading = ref(false);
const error = ref<unknown>(null);

const assignDialog = ref(false);
const assignForm = ref({ planId: '' });
const endTarget = ref<SubscriptionDto | null>(null);
const saving = ref(false);
const notFound = ref(false);

onMounted(async () => {
  try {
    plans.value = await apiGet<PlanDto[]>('/api/v1/platform/plans');
  } catch (e) {
    error.value = e;
  }
});

async function lookup(): Promise<void> {
  if (!tenantId.value) {
    return;
  }
  loading.value = true;
  error.value = null;
  notFound.value = false;
  subscription.value = null;
  try {
    subscription.value = await apiGet<SubscriptionDto>(`/api/v1/platform/tenants/${tenantId.value}/subscription`);
  } catch {
    // 404 = لا اشتراك — معلومة وليس خطأ.
    notFound.value = true;
  } finally {
    loading.value = false;
  }
}

async function assign(): Promise<void> {
  if (!tenantId.value) {
    return;
  }
  saving.value = true;
  error.value = null;
  try {
    await apiPost(`/api/v1/platform/tenants/${tenantId.value}/subscription`, assignForm.value, true);
    assignDialog.value = false;
    await lookup();
  } catch (e) {
    error.value = e;
  } finally {
    saving.value = false;
  }
}

async function endSubscription(): Promise<void> {
  if (!endTarget.value) {
    return;
  }
  saving.value = true;
  error.value = null;
  try {
    await apiPost(`/api/v1/platform/subscriptions/${endTarget.value.id}/end`, undefined, true);
    endTarget.value = null;
    await lookup();
  } catch (e) {
    error.value = e;
  } finally {
    saving.value = false;
  }
}
</script>

<template>
  <div>
    <PageHeader title="الاشتراكات" subtitle="اشتراك كل مستأجر — تعيين خطة أو إنهاء">
      <template #actions>
        <v-text-field
          v-model.number="tenantId"
          label="رقم المستأجر"
          type="number"
          density="compact"
          style="max-width: 150px"
          hide-details
          @keyup.enter="lookup"
        />
        <v-btn variant="tonal" color="primary" prepend-icon="mdi-magnify" @click="lookup">بحث</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <v-card v-if="loading" class="pa-8 text-center">
      <v-progress-circular indeterminate color="primary" />
    </v-card>

    <v-alert v-else-if="notFound" type="info" variant="tonal" class="mb-4">
      لا يوجد اشتراك لهذا المستأجر — عيّن خطة جديدة.
    </v-alert>

    <v-card v-else-if="subscription">
      <v-card-title class="text-subtitle-1">
        اشتراك المستأجر #{{ subscription.tenantId }}
        <v-chip size="small" :color="subscription.isActive ? 'success' : 'default'" variant="tonal" class="ms-2">
          {{ subscription.isActive ? 'نشط' : 'منتهٍ' }}
        </v-chip>
      </v-card-title>
      <v-card-text>
        <v-table density="compact">
          <tbody>
            <tr><td>الخطة</td><td class="text-start">{{ subscription.planName }} ({{ subscription.planCode }})</td></tr>
            <tr><td>بدأت</td><td class="text-start">{{ formatDateTime(subscription.startedAt) }}</td></tr>
            <tr><td>انتهت</td><td class="text-start">{{ subscription.endedAt ? formatDateTime(subscription.endedAt) : '—' }}</td></tr>
          </tbody>
        </v-table>
      </v-card-text>
      <v-card-actions>
        <v-btn variant="tonal" color="primary" prepend-icon="mdi-swap-horizontal" @click="assignDialog = true">تغيير الخطة</v-btn>
        <v-btn v-if="subscription.isActive" variant="tonal" color="error" prepend-icon="mdi-stop" @click="endTarget = subscription">إنهاء</v-btn>
      </v-card-actions>
    </v-card>

    <v-card v-else class="pa-8 text-center text-medium-emphasis">
      أدخل رقم المستأجر لعرض اشتراكه.
    </v-card>

    <!-- تعيين خطة -->
    <v-dialog v-model="assignDialog" max-width="440">
      <v-card>
        <v-card-title>اشتراك المستأجر #{{ tenantId }}</v-card-title>
        <v-card-text>
          <v-select
            v-model="assignForm.planId"
            :items="plans.filter((p) => p.isActive).map((p) => ({ value: p.id, title: `${p.name} (${p.code})` }))"
            label="الخطة *"
          />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="assignDialog = false">إلغاء</v-btn>
          <v-btn color="primary" :loading="saving" @click="assign">حفظ</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <ConfirmDialog
      :model-value="endTarget !== null"
      title="إنهاء الاشتراك"
      message="تأكيد إنهاء الاشتراك الحالي؟ (المنطق الحالي: FAIL-OPEN — الخدمة لا تتوقف)"
      confirm-text="إنهاء"
      confirm-color="error"
      :loading="saving"
      @confirm="endSubscription"
      @update:model-value="(v: boolean) => { if (!v) endTarget = null; }"
    />
  </div>
</template>
