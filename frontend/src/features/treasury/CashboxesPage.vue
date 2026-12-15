<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiGet, apiPatch, apiPost } from '../../core/api/client';
import type { CashboxDto, CreateCashboxRequest } from '../../core/api/types';
import { useAuthStore } from '../../core/auth/store';
import { money } from '../../shared/utils/format';
import { CASHBOX_TYPES } from '../../shared/utils/labels';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';

const auth = useAuthStore();
const items = ref<CashboxDto[]>([]);
const loading = ref(false);
const error = ref<unknown>(null);

const dialog = ref(false);
const form = ref<CreateCashboxRequest>({ name: '', currencyCode: '', type: 0 });
const saving = ref(false);

const rules = {
  required: (v: unknown) => !!v || 'هذا الحقل مطلوب',
  currency: (v: string) => /^[A-Z]{3}$/.test(v) || 'رمز العملة 3 أحرف كبيرة (مثل LYD)',
};

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    items.value = await apiGet<CashboxDto[]>('/api/v1/finance/cashboxes');
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

function openCreate(): void {
  form.value = { name: '', currencyCode: '', type: 0 };
  dialog.value = true;
}

async function save(): Promise<void> {
  saving.value = true;
  error.value = null;
  try {
    await apiPost('/api/v1/finance/cashboxes', { ...form.value, currencyCode: form.value.currencyCode.toUpperCase() }, true);
    dialog.value = false;
    await load();
  } catch (e) {
    error.value = e;
  } finally {
    saving.value = false;
  }
}

async function toggleActive(box: CashboxDto): Promise<void> {
  try {
    await apiPatch(`/api/v1/finance/cashboxes/${box.id}`, { name: box.name, isActive: !box.isActive });
    await load();
  } catch (e) {
    error.value = e;
  }
}

onMounted(() => void load());
</script>

<template>
  <div>
    <PageHeader title="الخزائن" subtitle="خزائن نقدية وحسابات بنكية متعددة العملات — الأرصدة مشتقة من سجل الحركات">
      <template #actions>
        <v-btn v-if="auth.can('TreasuryManage')" color="primary" prepend-icon="mdi-plus" @click="openCreate">خزينة جديدة</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <v-row>
      <v-col v-for="box in items" :key="box.id" cols="12" sm="6" lg="4" xl="3">
        <v-card :class="{ 'opacity-60': !box.isActive }">
          <v-card-text>
            <div class="d-flex align-center justify-space-between mb-2">
              <div class="d-flex align-center ga-2">
                <v-icon :icon="box.type === 1 ? 'mdi-bank' : 'mdi-cash'" color="secondary" />
                <span class="font-weight-bold">{{ box.name }}</span>
              </div>
              <v-chip size="small" variant="tonal" :color="box.isActive ? 'success' : 'default'">
                {{ box.isActive ? 'نشطة' : 'معطلة' }}
              </v-chip>
            </div>
            <div class="text-h6 mb-1">{{ money(box.cachedBalance, box.currencyCode) }}</div>
            <div class="text-caption text-medium-emphasis">
              {{ CASHBOX_TYPES[box.type] ?? box.type }} · MWA: {{ box.mwaBookRate }}
            </div>
          </v-card-text>
          <v-card-actions class="px-4 pb-3">
            <v-btn size="small" variant="tonal" color="primary" :to="{ name: 'cashbox-detail', params: { id: box.id } }">التفاصيل والحركات</v-btn>
            <v-btn v-if="auth.can('TreasuryManage')" size="small" variant="text" @click="toggleActive(box)">
              {{ box.isActive ? 'تعطيل' : 'تفعيل' }}
            </v-btn>
          </v-card-actions>
        </v-card>
      </v-col>
    </v-row>

    <v-dialog v-model="dialog" max-width="480">
      <v-card>
        <v-card-title>خزينة جديدة</v-card-title>
        <v-card-text>
          <v-text-field v-model="form.name" label="الاسم *" :rules="[rules.required]" class="mb-2" />
          <v-text-field
            v-model="form.currencyCode"
            label="العملة * (ثابتة بعد الإنشاء)"
            :rules="[rules.required, rules.currency]"
            class="mb-2"
            placeholder="LYD"
          />
          <v-select
            v-model="form.type"
            :items="Object.entries(CASHBOX_TYPES).map(([value, title]) => ({ value: Number(value), title }))"
            label="النوع"
          />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="dialog = false">إلغاء</v-btn>
          <v-btn color="primary" :loading="saving" @click="save">إنشاء</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
