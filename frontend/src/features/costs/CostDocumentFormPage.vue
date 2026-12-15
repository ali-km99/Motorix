<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { useRouter } from 'vue-router';
import { apiGet, apiPost } from '../../core/api/client';
import type { CashboxDto, CreateCostDocumentRequest, SupplierDto } from '../../core/api/types';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';
import { COST_TREATMENTS, COST_TYPES } from '../../shared/utils/labels';

const router = useRouter();
const suppliers = ref<SupplierDto[]>([]);
const cashboxes = ref<CashboxDto[]>([]);
const error = ref<unknown>(null);
const saving = ref(false);
const valid = ref(false);

const form = ref<CreateCostDocumentRequest & { cashboxId: number | null }>({
  costType: 0,
  treatment: 0,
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
    const [supplierList, cashboxList] = await Promise.all([
      apiGet<SupplierDto[]>('/api/v1/finance/suppliers'),
      apiGet<CashboxDto[]>('/api/v1/finance/cashboxes'),
    ]);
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
    await apiPost('/api/v1/finance/cost-documents', form.value, true);
    await router.push({ name: 'cost-documents' });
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
    <PageHeader title="مستند تكلفة جديد" subtitle="الشحن/الجمارك/الرسوم — معالجة رأسمالية أو تشغيلية">
      <template #actions>
        <v-btn variant="text" prepend-icon="mdi-arrow-right" :to="{ name: 'cost-documents' }">رجوع</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <v-form v-model="valid" @submit.prevent="save">
      <v-card>
        <v-card-text>
          <v-row dense>
            <v-col cols="6" md="3">
              <v-select v-model="form.costType" :items="Object.entries(COST_TYPES).map(([value, title]) => ({ value: Number(value), title }))" label="نوع التكلفة *" :rules="[rules.required]" />
            </v-col>
            <v-col cols="6" md="3">
              <v-select
                v-model="form.treatment"
                :items="Object.entries(COST_TREATMENTS).map(([value, title]) => ({ value: Number(value), title }))"
                label="المعالجة *"
                hint="الرأسمي يدخل تكلفة السيارة — التشغيلي مصروف فوري"
                persistent-hint
                :rules="[rules.required]"
              />
            </v-col>
            <v-col cols="6" md="3">
              <v-select v-model="form.supplierId" :items="suppliers.map((s) => ({ value: s.id, title: s.name }))" label="المورد (اختياري)" clearable />
            </v-col>
            <v-col cols="6" md="3">
              <v-select v-model="form.cashboxId" :items="cashboxes.map((b) => ({ value: b.id, title: `${b.name} (${b.currencyCode})` }))" label="الخزينة (إن كان نقدياً)" clearable />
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
          <v-btn type="submit" color="primary" :loading="saving" prepend-icon="mdi-content-save">إنشاء (مسودة)</v-btn>
        </v-card-actions>
      </v-card>
    </v-form>
    <div class="text-caption text-medium-emphasis mt-2">
      بعد الإنشاء: وزّع التكلفة على السيارات من صفحة المستندات (قبل الترحيل) — مجموع التوزيع = مبلغ المستند.
    </div>
  </div>
</template>
