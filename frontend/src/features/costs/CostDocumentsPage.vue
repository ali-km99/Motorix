<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiGet, apiPost, apiPut } from '../../core/api/client';
import type { CarDto, CostAllocationSpec, CostDocumentDto, DocumentDto, PagedResult, UpdateCostAllocationsRequest } from '../../core/api/types';
import { useAuthStore } from '../../core/auth/store';
import { money, formatDate } from '../../shared/utils/format';
import { ALLOCATION_METHODS, COST_TREATMENTS, COST_TYPES } from '../../shared/utils/labels';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';
import DocumentsTable from '../../shared/components/DocumentsTable.vue';
import ConfirmDialog from '../../shared/components/ConfirmDialog.vue';

const auth = useAuthStore();
const table = ref<InstanceType<typeof DocumentsTable> | null>(null);
const cars = ref<CarDto[]>([]);
const error = ref<unknown>(null);
const loading = ref(false);

const detail = ref<CostDocumentDto | null>(null);
const detailDialog = ref(false);
const action = ref<'post' | 'reverse' | 'allocations' | null>(null);
const reverseReason = ref('');

const allocMethod = ref(0);
const allocRows = ref<CostAllocationSpec[]>([]);
const saving = ref(false);

const rules = {
  required: (v: unknown) => !!v || 'هذا الحقل مطلوب',
};

async function load(): Promise<void> {
  error.value = null;
  try {
    const carsPage = await apiGet<PagedResult<CarDto>>('/api/v1/cars', { page: 1, pageSize: 50 });
    cars.value = carsPage.items;
    await table.value?.reload();
  } catch (e) {
    error.value = e;
  }
}

function carLabel(id: number): string {
  const car = cars.value.find((c) => c.id === id);
  return car ? `#${car.id} ${car.brand} ${car.model}` : `#${id}`;
}

async function showDetail(doc: DocumentDto): Promise<void> {
  error.value = null;
  loading.value = true;
  try {
    detail.value = await apiGet<CostDocumentDto>(`/api/v1/finance/cost-documents/${doc.id}`);
    detailDialog.value = true;
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

function openAllocations(): void {
  if (!detail.value) {
    return;
  }
  allocRows.value = detail.value.allocations.map((a) => ({ carId: a.carId, amount: a.amount, weight: a.weight, ratio: a.ratio, notes: a.notes }));
  if (allocRows.value.length === 0) {
    allocRows.value = [{ carId: 0, amount: null, weight: null, ratio: null, notes: '' }];
  }
  action.value = 'allocations';
}

function addAllocRow(): void {
  allocRows.value.push({ carId: 0, amount: null, weight: null, ratio: null, notes: '' });
}

async function applyAction(): Promise<void> {
  if (!detail.value || !action.value) {
    return;
  }
  saving.value = true;
  error.value = null;
  const id = detail.value.documentId;
  try {
    if (action.value === 'post') {
      await apiPost(`/api/v1/finance/cost-documents/${id}/post`, undefined, true);
    } else if (action.value === 'reverse') {
      await apiPost(`/api/v1/finance/cost-documents/${id}/reverse`, { reason: reverseReason.value }, true);
    } else if (action.value === 'allocations') {
      const request: UpdateCostAllocationsRequest = {
        method: allocMethod.value,
        allocations: allocRows.value.filter((a) => a.carId > 0),
      };
      await apiPut(`/api/v1/finance/cost-documents/${id}/allocations`, request);
    }
    action.value = null;
    detailDialog.value = false;
    await load();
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
    <PageHeader title="مستندات التكلفة" subtitle="شحن/جمارك/رسوم — توزيع على السيارات بسبع طرق (المجموع = المستند)">
      <template #actions>
        <v-btn v-if="auth.can('CostsManage')" color="primary" prepend-icon="mdi-plus" :to="{ name: 'cost-document-new' }">مستند جديد</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <DocumentsTable ref="table" :doc-type="2" title="المستندات" @select="showDetail" />

    <v-dialog v-model="detailDialog" max-width="720">
      <v-card v-if="detail">
        <v-card-title class="d-flex align-center">
          مستند تكلفة {{ detail.docNumber }}
          <v-spacer />
          <v-chip size="small" variant="tonal">{{ detail.status === 1 ? 'مرحّل' : detail.status === 0 ? 'مسودة' : 'مغلق' }}</v-chip>
        </v-card-title>
        <v-card-text>
          <v-table density="compact" class="mb-4">
            <tbody>
              <tr><td>النوع</td><td class="text-start">{{ COST_TYPES[detail.costType] ?? detail.costType }}</td></tr>
              <tr><td>المعالجة</td><td class="text-start">{{ COST_TREATMENTS[detail.treatment] ?? detail.treatment }}</td></tr>
              <tr><td>التاريخ</td><td class="text-start">{{ formatDate(detail.docDate) }}</td></tr>
              <tr><td>المبلغ</td><td class="text-start">{{ money(detail.originalAmount, detail.currencyCode) }}</td></tr>
              <tr><td>المعادل الوظيفي</td><td class="text-start">{{ money(detail.functionalAmount) }}</td></tr>
              <tr><td>المتبقي (التزام)</td><td class="text-start">{{ money(detail.outstandingFunctional) }}</td></tr>
            </tbody>
          </v-table>

          <div class="d-flex align-center mb-1">
            <div class="text-subtitle-2">التوزيع على السيارات</div>
            <v-spacer />
            <v-btn v-if="detail.status === 0 && auth.can('CostsManage')" size="small" variant="tonal" @click="openAllocations">تعديل التوزيع</v-btn>
          </div>
          <v-table density="compact">
            <thead>
              <tr><th>السيارة</th><th>المبلغ</th><th>الوزن</th><th>النسبة</th></tr>
            </thead>
            <tbody>
              <tr v-for="alloc in detail.allocations" :key="alloc.id">
                <td>{{ carLabel(alloc.carId) }}</td>
                <td>{{ money(alloc.amount) }}</td>
                <td>{{ alloc.weight ?? '—' }}</td>
                <td>{{ alloc.ratio ?? '—' }}</td>
              </tr>
              <tr v-if="!detail.allocations.length">
                <td colspan="4" class="text-medium-emphasis">لا يوجد توزيع بعد</td>
              </tr>
            </tbody>
          </v-table>
        </v-card-text>
        <v-card-actions class="px-4 pb-4">
          <v-btn v-if="detail.status === 0 && auth.can('CostsManage')" color="success" variant="tonal" @click="action = 'post'">ترحيل</v-btn>
          <v-btn v-if="detail.status === 1 && auth.can('CostsManage')" color="error" variant="tonal" @click="action = 'reverse'">عكس</v-btn>
          <v-spacer />
          <v-btn variant="text" @click="detailDialog = false">إغلاق</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <ConfirmDialog
      :model-value="action === 'post' || action === 'reverse'"
      :title="action === 'post' ? 'ترحيل مستند التكلفة' : 'عكس مستند التكلفة'"
      confirm-text="تأكيد"
      :confirm-color="action === 'reverse' ? 'error' : 'primary'"
      :loading="saving"
      @confirm="applyAction"
      @update:model-value="(v: boolean) => { if (!v) action = null; }"
    >
      <v-textarea v-if="action === 'reverse'" v-model="reverseReason" label="السبب *" rows="2" />
      <div v-else>تأكيد الترحيل؟ يولّد مكوّنات التكلفة والالتزام/النقد حسب المعالجة.</div>
    </ConfirmDialog>

    <!-- محرر التوزيع -->
    <v-dialog :model-value="action === 'allocations'" max-width="680" @update:model-value="(v: boolean) => { if (!v) action = null; }">
      <v-card>
        <v-card-title>توزيع التكلفة</v-card-title>
        <v-card-text>
          <v-select
            v-model="allocMethod"
            :items="Object.entries(ALLOCATION_METHODS).map(([value, title]) => ({ value: Number(value), title }))"
            label="طريقة التوزيع"
            class="mb-2"
            :rules="[rules.required]"
          />
          <v-row v-for="(row, index) in allocRows" :key="index" dense class="align-center">
            <v-col cols="4">
              <v-select
                v-model="row.carId"
                :items="cars.map((c) => ({ value: c.id, title: `#${c.id} ${c.brand} ${c.model}` }))"
                label="السيارة"
                hide-details
              />
            </v-col>
            <v-col cols="3"><v-text-field v-model.number="row.amount" type="number" label="المبلغ" hide-details /></v-col>
            <v-col cols="2"><v-text-field v-model.number="row.weight" type="number" label="الوزن" hide-details /></v-col>
            <v-col cols="2"><v-text-field v-model.number="row.ratio" type="number" label="النسبة" hide-details /></v-col>
            <v-col cols="1">
              <v-btn icon="mdi-delete" variant="text" color="error" size="small" :disabled="allocRows.length === 1" @click="allocRows.splice(index, 1)" />
            </v-col>
          </v-row>
          <v-btn size="small" variant="tonal" class="mt-2" prepend-icon="mdi-plus" @click="addAllocRow">إضافة سطر</v-btn>
          <div class="text-caption text-medium-emphasis mt-2">المجموع يجب أن يساوي مبلغ المستند (أكبر باقٍ للتقريب — BR-A2).</div>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="action = null">إلغاء</v-btn>
          <v-btn color="primary" :loading="saving" @click="applyAction">حفظ التوزيع</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
