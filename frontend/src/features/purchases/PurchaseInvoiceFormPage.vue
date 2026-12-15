<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { useRouter } from 'vue-router';
import { apiGet, apiPost } from '../../core/api/client';
import type { CarDto, CreatePurchaseInvoiceRequest, PagedResult, PurchaseLineSpec, SupplierDto } from '../../core/api/types';
import { money } from '../../shared/utils/format';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';

const router = useRouter();
const suppliers = ref<SupplierDto[]>([]);
const cars = ref<CarDto[]>([]);
const error = ref<unknown>(null);
const saving = ref(false);
const valid = ref(false);

const form = ref({
  supplierId: 0,
  currencyCode: 'USD',
  docDate: new Date().toISOString().slice(0, 10),
  dueDate: '' as string,
  recognitionRate: null as number | null,
  notes: '',
});

const lines = ref<PurchaseLineSpec[]>([{ carId: 0, description: '', originalAmount: 0, recognitionRate: null }]);

const total = computed(() => lines.value.reduce((sum, line) => sum + (line.originalAmount || 0), 0));

const rules = {
  required: (v: unknown) => !!v || 'هذا الحقل مطلوب',
  positive: (v: number) => v > 0 || 'المبلغ يجب أن يكون أكبر من صفر',
};

async function load(): Promise<void> {
  try {
    const [supplierList, carsPage] = await Promise.all([
      apiGet<SupplierDto[]>('/api/v1/finance/suppliers'),
      apiGet<PagedResult<CarDto>>('/api/v1/cars', { page: 1, pageSize: 50 }),
    ]);
    suppliers.value = supplierList;
    cars.value = carsPage.items;
  } catch (e) {
    error.value = e;
  }
}

function addLine(): void {
  lines.value.push({ carId: 0, description: '', originalAmount: 0, recognitionRate: null });
}

function removeLine(index: number): void {
  lines.value.splice(index, 1);
}

async function save(): Promise<void> {
  saving.value = true;
  error.value = null;
  try {
    const request: CreatePurchaseInvoiceRequest = {
      supplierId: form.value.supplierId,
      currencyCode: form.value.currencyCode.toUpperCase(),
      docDate: form.value.docDate || null,
      dueDate: form.value.dueDate || null,
      recognitionRate: form.value.recognitionRate,
      notes: form.value.notes || null,
      lines: lines.value.map((line) => ({ ...line, description: line.description || null })),
    };
    await apiPost('/api/v1/finance/purchase-invoices', request, true);
    await router.push({ name: 'purchase-invoices' });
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
    <PageHeader title="فاتورة شراء جديدة" subtitle="أسطر الفاتورة — كل سطر بسيارة وسعر اعتراف (سعر المعاملة)">
      <template #actions>
        <v-btn variant="text" prepend-icon="mdi-arrow-right" :to="{ name: 'purchase-invoices' }">رجوع</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <v-form v-model="valid" @submit.prevent="save">
      <v-card class="mb-4">
        <v-card-text>
          <v-row dense>
            <v-col cols="12" md="4">
              <v-select
                v-model="form.supplierId"
                :items="suppliers.map((s) => ({ value: s.id, title: s.name }))"
                label="المورد *"
                :rules="[rules.required]"
              />
            </v-col>
            <v-col cols="6" md="2"><v-text-field v-model="form.currencyCode" label="العملة *" :rules="[rules.required]" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model="form.docDate" type="date" label="التاريخ" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model="form.dueDate" type="date" label="الاستحقاق" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model.number="form.recognitionRate" type="number" label="سعر الاعتراف" /></v-col>
            <v-col cols="12"><v-textarea v-model="form.notes" label="ملاحظات" rows="2" /></v-col>
          </v-row>
        </v-card-text>
      </v-card>

      <v-card class="mb-4">
        <v-card-title class="d-flex align-center py-3">
          <span class="text-subtitle-1">الأسطر</span>
          <v-spacer />
          <v-btn size="small" variant="tonal" prepend-icon="mdi-plus" @click="addLine">سطر</v-btn>
        </v-card-title>
        <v-card-text>
          <v-row v-for="(line, index) in lines" :key="index" dense class="mb-1 align-center">
            <v-col cols="12" md="3">
              <v-select
                v-model="line.carId"
                :items="cars.map((c) => ({ value: c.id, title: `#${c.id} ${c.brand} ${c.model} ${c.year}` }))"
                label="السيارة *"
                :rules="[rules.required]"
              />
            </v-col>
            <v-col cols="12" md="3"><v-text-field v-model="line.description" label="الوصف" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model.number="line.originalAmount" type="number" label="المبلغ *" :rules="[rules.required, rules.positive]" /></v-col>
            <v-col cols="4" md="2"><v-text-field v-model.number="line.recognitionRate" type="number" label="سعر الاعتراف" /></v-col>
            <v-col cols="2" md="1" class="text-center">
              <v-btn icon="mdi-delete" variant="text" color="error" size="small" :disabled="lines.length === 1" @click="removeLine(index)" />
            </v-col>
          </v-row>
          <div class="text-subtitle-2">الإجمالي: {{ money(total, form.currencyCode) }}</div>
        </v-card-text>
      </v-card>

      <v-btn type="submit" color="primary" size="large" :loading="saving" prepend-icon="mdi-content-save">إنشاء الفاتورة</v-btn>
    </v-form>
  </div>
</template>
