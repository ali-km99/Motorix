<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { useRouter } from 'vue-router';
import { apiGet, apiPost } from '../../core/api/client';
import type { CarDto, CreateMaintenanceOrderRequest, MaintenanceCenterDto, PagedResult } from '../../core/api/types';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';
import { COST_TREATMENTS } from '../../shared/utils/labels';

const router = useRouter();
const cars = ref<CarDto[]>([]);
const centers = ref<MaintenanceCenterDto[]>([]);
const error = ref<unknown>(null);
const saving = ref(false);
const valid = ref(false);

const form = ref<CreateMaintenanceOrderRequest>({
  carId: 0,
  centerId: 0,
  issueDescription: '',
  treatment: 1,
  currencyCode: 'LYD',
  originalAmount: 0,
  docDate: new Date().toISOString().slice(0, 10),
  dueDate: null,
  recognitionRate: null,
  notes: '',
});

const rules = {
  required: (v: unknown) => !!v || 'هذا الحقل مطلوب',
  positive: (v: number) => v > 0 || 'المبلغ يجب أن يكون أكبر من صفر',
};

async function load(): Promise<void> {
  try {
    const [carsPage, centerList] = await Promise.all([
      apiGet<PagedResult<CarDto>>('/api/v1/cars', { page: 1, pageSize: 50 }),
      apiGet<MaintenanceCenterDto[]>('/api/v1/finance/maintenance-centers'),
    ]);
    cars.value = carsPage.items;
    centers.value = centerList;
  } catch (e) {
    error.value = e;
  }
}

async function save(): Promise<void> {
  saving.value = true;
  error.value = null;
  try {
    await apiPost('/api/v1/finance/maintenance-orders', form.value, true);
    await router.push({ name: 'maintenance-orders' });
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
    <PageHeader title="أمر صيانة جديد" subtitle="العطل والمعالجة — رأسمالي (قبل البيع فقط) أو تشغيلي">
      <template #actions>
        <v-btn variant="text" prepend-icon="mdi-arrow-right" :to="{ name: 'maintenance-orders' }">رجوع</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <v-form v-model="valid" @submit.prevent="save">
      <v-card>
        <v-card-text>
          <v-row dense>
            <v-col cols="6" md="3">
              <v-select v-model="form.carId" :items="cars.map((c) => ({ value: c.id, title: `#${c.id} ${c.brand} ${c.model}` }))" label="السيارة *" :rules="[rules.required]" />
            </v-col>
            <v-col cols="6" md="3">
              <v-select v-model="form.centerId" :items="centers.map((c) => ({ value: c.id, title: c.name }))" label="المركز *" :rules="[rules.required]" />
            </v-col>
            <v-col cols="6" md="3">
              <v-select
                v-model="form.treatment"
                :items="Object.entries(COST_TREATMENTS).map(([value, title]) => ({ value: Number(value), title }))"
                label="المعالجة *"
                hint="الرأسمي قبل البيع فقط"
                persistent-hint
              />
            </v-col>
            <v-col cols="6" md="3"><v-text-field v-model="form.currencyCode" label="العملة *" :rules="[rules.required]" /></v-col>
            <v-col cols="12"><v-textarea v-model="form.issueDescription" label="وصف العطل *" :rules="[rules.required]" rows="2" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model.number="form.originalAmount" type="number" label="المبلغ *" :rules="[rules.required, rules.positive]" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model="form.docDate" type="date" label="التاريخ" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model="form.dueDate" type="date" label="الاستحقاق" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model.number="form.recognitionRate" type="number" label="سعر الاعتراف" /></v-col>
            <v-col cols="12"><v-textarea v-model="form.notes" label="ملاحظات" rows="2" /></v-col>
          </v-row>
        </v-card-text>
        <v-card-actions class="px-4 pb-4">
          <v-btn type="submit" color="primary" :loading="saving" prepend-icon="mdi-content-save">إنشاء</v-btn>
        </v-card-actions>
      </v-card>
    </v-form>
  </div>
</template>
