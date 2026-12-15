<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { useRouter } from 'vue-router';
import { apiGet, apiPost } from '../../core/api/client';
import type { CashboxDto, CreateExpenseRequest, ExpenseCategoryDto, SupplierDto } from '../../core/api/types';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';

const router = useRouter();
const categories = ref<ExpenseCategoryDto[]>([]);
const suppliers = ref<SupplierDto[]>([]);
const cashboxes = ref<CashboxDto[]>([]);
const error = ref<unknown>(null);
const saving = ref(false);
const valid = ref(false);

const form = ref<CreateExpenseRequest>({
  categoryId: 0,
  description: '',
  supplierId: null,
  cashboxId: null,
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
    const [categoryList, supplierList, cashboxList] = await Promise.all([
      apiGet<ExpenseCategoryDto[]>('/api/v1/finance/expense-categories'),
      apiGet<SupplierDto[]>('/api/v1/finance/suppliers'),
      apiGet<CashboxDto[]>('/api/v1/finance/cashboxes'),
    ]);
    categories.value = categoryList;
    suppliers.value = supplierList;
    cashboxes.value = cashboxList;
  } catch (e) {
    error.value = e;
  }
}

async function save(): Promise<void> {
  saving.value = true;
  error.value = null;
  try {
    await apiPost('/api/v1/finance/expenses', form.value, true);
    await router.push({ name: 'expenses' });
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
    <PageHeader title="مصروف تشغيلي جديد" subtitle="لا يدخل تكلفة السيارة — يُرحَّل كمصروف تشغيلي">
      <template #actions>
        <v-btn variant="text" prepend-icon="mdi-arrow-right" :to="{ name: 'expenses' }">رجوع</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <v-form v-model="valid" @submit.prevent="save">
      <v-card>
        <v-card-text>
          <v-row dense>
            <v-col cols="6" md="3">
              <v-select v-model="form.categoryId" :items="categories.map((c) => ({ value: c.id, title: c.name }))" label="التصنيف *" :rules="[rules.required]" />
            </v-col>
            <v-col cols="6" md="3"><v-text-field v-model="form.description" label="الوصف" /></v-col>
            <v-col cols="6" md="3">
              <v-select v-model="form.supplierId" :items="suppliers.map((s) => ({ value: s.id, title: s.name }))" label="المورد (اختياري)" clearable />
            </v-col>
            <v-col cols="6" md="3">
              <v-select v-model="form.cashboxId" :items="cashboxes.map((b) => ({ value: b.id, title: `${b.name} (${b.currencyCode})` }))" label="الخزينة (إن نقدياً)" clearable />
            </v-col>
            <v-col cols="6" md="2"><v-text-field v-model="form.currencyCode" label="العملة *" :rules="[rules.required]" /></v-col>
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
