<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { useRouter } from 'vue-router';
import { apiGet, apiPost } from '../../core/api/client';
import type { CarDto, CashboxDto, CreateSaleRequest, CustomerDto, PagedResult, SaleInstallmentSpec } from '../../core/api/types';
import { money } from '../../shared/utils/format';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';

const router = useRouter();
const cars = ref<CarDto[]>([]);
const customers = ref<CustomerDto[]>([]);
const cashboxes = ref<CashboxDto[]>([]);
const error = ref<unknown>(null);
const saving = ref(false);
const valid = ref(false);

const form = ref({
  carId: 0,
  customerId: 0,
  cashboxId: null as number | null,
  currencyCode: 'LYD',
  originalAmount: 0,
  docDate: new Date().toISOString().slice(0, 10),
  dueDate: '' as string,
  recognitionRate: null as number | null,
  notes: '',
});

const installments = ref<SaleInstallmentSpec[]>([]);
const withInstallments = ref(false);

const rules = {
  required: (v: unknown) => !!v || 'هذا الحقل مطلوب',
  positive: (v: number) => v > 0 || 'المبلغ يجب أن يكون أكبر من صفر',
};

async function load(): Promise<void> {
  try {
    const [carsPage, customerPage, cashboxList] = await Promise.all([
      apiGet<PagedResult<CarDto>>('/api/v1/cars', { page: 1, pageSize: 50 }),
      apiGet<PagedResult<CustomerDto>>('/api/v1/customers', { page: 1, pageSize: 50 }),
      apiGet<CashboxDto[]>('/api/v1/finance/cashboxes'),
    ]);
    cars.value = carsPage.items;
    customers.value = customerPage.items;
    cashboxes.value = cashboxList;
  } catch (e) {
    error.value = e;
  }
}

function addInstallment(): void {
  installments.value.push({ dueDate: '', originalAmount: 0, notes: '' });
}

async function save(): Promise<void> {
  saving.value = true;
  error.value = null;
  try {
    const request: CreateSaleRequest = {
      carId: form.value.carId,
      customerId: form.value.customerId,
      cashboxId: form.value.cashboxId,
      currencyCode: form.value.currencyCode.toUpperCase(),
      originalAmount: form.value.originalAmount,
      docDate: form.value.docDate || null,
      dueDate: form.value.dueDate || null,
      recognitionRate: form.value.recognitionRate,
      installments: withInstallments.value ? installments.value.filter((i) => i.dueDate && i.originalAmount > 0) : null,
      notes: form.value.notes || null,
    };
    await apiPost('/api/v1/finance/sales', request, true);
    await router.push({ name: 'sales' });
  } catch (e) {
    error.value = e;
  } finally {
    saving.value = false;
  }
}

onMounted(() => void load());
</script>

<template>
  <div>
    <PageHeader title="بيع جديد" subtitle="snapshot للتكلفة والربح عند الترحيل — مع أقساط اختيارية">
      <template #actions>
        <v-btn variant="text" prepend-icon="mdi-arrow-right" :to="{ name: 'sales' }">رجوع</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <v-form v-model="valid" @submit.prevent="save">
      <v-card class="mb-4">
        <v-card-text>
          <v-row dense>
            <v-col cols="6" md="3">
              <v-select v-model="form.carId" :items="cars.map((c) => ({ value: c.id, title: `#${c.id} ${c.brand} ${c.model} ${c.year}` }))" label="السيارة *" :rules="[rules.required]" />
            </v-col>
            <v-col cols="6" md="3">
              <v-select v-model="form.customerId" :items="customers.map((c) => ({ value: c.id, title: c.name }))" label="العميل *" :rules="[rules.required]" />
            </v-col>
            <v-col cols="6" md="3">
              <v-select v-model="form.cashboxId" :items="cashboxes.map((b) => ({ value: b.id, title: `${b.name} (${b.currencyCode})` }))" label="الخزينة (نقدي فوري)" clearable />
            </v-col>
            <v-col cols="6" md="3"><v-text-field v-model="form.currencyCode" label="العملة *" :rules="[rules.required]" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model.number="form.originalAmount" type="number" label="المبلغ *" :rules="[rules.required, rules.positive]" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model="form.docDate" type="date" label="التاريخ" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model="form.dueDate" type="date" label="الاستحقاق" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model.number="form.recognitionRate" type="number" label="سعر الاعتراف" /></v-col>
            <v-col cols="12"><v-textarea v-model="form.notes" label="ملاحظات" rows="2" /></v-col>
            <v-col cols="12"><v-switch v-model="withInstallments" label="تقسيط (أقساط)" color="primary" hide-details /></v-col>
          </v-row>
        </v-card-text>
      </v-card>

      <v-card v-if="withInstallments" class="mb-4">
        <v-card-title class="d-flex align-center py-3">
          <span class="text-subtitle-1">الأقساط</span>
          <v-spacer />
          <v-btn size="small" variant="tonal" prepend-icon="mdi-plus" @click="addInstallment">قسط</v-btn>
        </v-card-title>
        <v-card-text>
          <v-row v-for="(inst, index) in installments" :key="index" dense class="align-center">
            <v-col cols="4"><v-text-field v-model="inst.dueDate" type="date" label="الاستحقاق *" hide-details /></v-col>
            <v-col cols="3"><v-text-field v-model.number="inst.originalAmount" type="number" label="المبلغ *" hide-details /></v-col>
            <v-col cols="4"><v-text-field v-model="inst.notes" label="ملاحظات" hide-details /></v-col>
            <v-col cols="1">
              <v-btn icon="mdi-delete" variant="text" color="error" size="small" @click="installments.splice(index, 1)" />
            </v-col>
          </v-row>
          <div class="text-caption text-medium-emphasis mt-2">
            مجموع الأقساط: {{ money(installments.reduce((s, i) => s + (i.originalAmount || 0), 0), form.currencyCode) }}
          </div>
        </v-card-text>
      </v-card>

      <v-btn type="submit" color="primary" size="large" :loading="saving" prepend-icon="mdi-content-save">إنشاء البيع</v-btn>
    </v-form>
  </div>
</template>
