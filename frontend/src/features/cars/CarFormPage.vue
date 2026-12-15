<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { useRoute, useRouter } from 'vue-router';
import { apiDelete, apiGet, apiPost, apiPut } from '../../core/api/client';
import type { CarDto, CarImageDto, CarStatusItem, CreateCarRequest } from '../../core/api/types';
import { useAuthStore } from '../../core/auth/store';
import { LISTING_STATUS } from '../../shared/utils/labels';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';
import ConfirmDialog from '../../shared/components/ConfirmDialog.vue';

const route = useRoute();
const router = useRouter();
const auth = useAuthStore();

const carId = computed(() => (route.params.id ? Number(route.params.id) : null));
const isEdit = computed(() => carId.value !== null);

const emptyForm = {
  brand: '',
  model: '',
  year: new Date().getFullYear(),
  statusId: null as number | null,
  exteriorColor: '',
  interiorColor: '',
  sellingPrice: null as number | null,
  listingCurrencyCode: '',
  vinNumber: '',
  numberOfSeats: null as number | null,
  transmission: '',
  fuelType: '',
  specs: '',
  engineSize: null as number | null,
  bodyType: '',
  bodyCondition: '',
  mileage: null as number | null,
  mileageUnit: 'km',
  condition: '',
  hasLicense: false,
  hasInsurance: false,
  hasCustomsClearance: false,
  paymentMethod: '',
};

const form = ref({ ...emptyForm });
const images = ref<CarImageDto[]>([]);
const statuses = ref<CarStatusItem[]>([]);
const loading = ref(false);
const saving = ref(false);
const error = ref<unknown>(null);
const valid = ref(false);
const newImageUrl = ref('');
const confirmStatus = ref<number | null>(null);

const rules = {
  required: (v: unknown) => !!v || 'هذا الحقل مطلوب',
  year: (v: number) => (v >= 1950 && v <= 2100) || 'سنة غير صالحة',
  vin: (v: string) => !v || /^[A-HJ-NPR-Z0-9]{17}$/.test(v) || 'رقم VIN غير صالح (17 حرفاً)',
};

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    statuses.value = await apiGet<CarStatusItem[]>('/api/v1/cars/statuses');
    if (isEdit.value) {
      const car = await apiGet<CarDto>(`/api/v1/cars/${carId.value}`);
      form.value = {
        brand: car.brand,
        model: car.model,
        year: car.year,
        statusId: car.statusId,
        exteriorColor: car.exteriorColor ?? '',
        interiorColor: car.interiorColor ?? '',
        sellingPrice: car.sellingPrice,
        listingCurrencyCode: car.listingCurrencyCode ?? '',
        vinNumber: car.vinNumber ?? '',
        numberOfSeats: car.numberOfSeats,
        transmission: car.transmission ?? '',
        fuelType: car.fuelType ?? '',
        specs: car.specs ?? '',
        engineSize: car.engineSize,
        bodyType: car.bodyType ?? '',
        bodyCondition: car.bodyCondition ?? '',
        mileage: car.mileage,
        mileageUnit: car.mileageUnit ?? 'km',
        condition: car.condition ?? '',
        hasLicense: car.hasLicense,
        hasInsurance: car.hasInsurance,
        hasCustomsClearance: car.hasCustomsClearance,
        paymentMethod: car.paymentMethod ?? '',
      };
    }
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

function buildRequest(): CreateCarRequest {
  return {
    brand: form.value.brand.trim(),
    model: form.value.model.trim(),
    year: form.value.year,
    statusId: form.value.statusId!,
    exteriorColor: form.value.exteriorColor || null,
    interiorColor: form.value.interiorColor || null,
    sellingPrice: form.value.sellingPrice,
    listingCurrencyCode: form.value.listingCurrencyCode || null,
    vinNumber: form.value.vinNumber || null,
    numberOfSeats: form.value.numberOfSeats,
    transmission: form.value.transmission || null,
    fuelType: form.value.fuelType || null,
    specs: form.value.specs || null,
    engineSize: form.value.engineSize,
    bodyType: form.value.bodyType || null,
    bodyCondition: form.value.bodyCondition || null,
    mileage: form.value.mileage,
    mileageUnit: form.value.mileageUnit || null,
    condition: form.value.condition || null,
    hasLicense: form.value.hasLicense,
    hasInsurance: form.value.hasInsurance,
    hasCustomsClearance: form.value.hasCustomsClearance,
    paymentMethod: form.value.paymentMethod || null,
  };
}

async function save(): Promise<void> {
  if (!valid.value) {
    return;
  }
  saving.value = true;
  error.value = null;
  try {
    if (isEdit.value) {
      await apiPut(`/api/v1/cars/${carId.value}`, buildRequest());
    } else {
      const created = await apiPost<CarDto>('/api/v1/cars', buildRequest());
      await router.replace({ name: 'car-detail', params: { id: created.id } });
    }
  } catch (e) {
    error.value = e;
  } finally {
    saving.value = false;
  }
}

async function addImage(): Promise<void> {
  if (!newImageUrl.value.trim()) {
    return;
  }
  try {
    // ملاحظة: لا يوجد GET لقائمة الصور في العقد الحالي — نحتفظ بالمحليات من هذه الجلسة.
    const image = await apiPost<CarImageDto>(`/api/v1/cars/${carId.value}/images`, {
      imageUrl: newImageUrl.value.trim(),
      isPrimary: images.value.length === 0,
      sortOrder: images.value.length,
    });
    images.value.push(image);
    newImageUrl.value = '';
  } catch (e) {
    error.value = e;
  }
}

async function makePrimary(imageId: number): Promise<void> {
  try {
    await apiPut(`/api/v1/cars/${carId.value}/images/${imageId}/primary`);
    images.value = images.value.map((img) => ({ ...img, isPrimary: img.id === imageId }));
  } catch (e) {
    error.value = e;
  }
}

async function removeImage(imageId: number): Promise<void> {
  try {
    await apiDelete(`/api/v1/cars/${carId.value}/images/${imageId}`);
    images.value = images.value.filter((img) => img.id !== imageId);
  } catch (e) {
    error.value = e;
  }
}

async function applyStatus(): Promise<void> {
  if (confirmStatus.value === null) {
    return;
  }
  try {
    await apiPost(`/api/v1/cars/${carId.value}/status`, { listingStatus: confirmStatus.value });
    confirmStatus.value = null;
    await load();
  } catch (e) {
    error.value = e;
  }
}

onMounted(() => void load());
</script>

<template>
  <div>
    <PageHeader :title="isEdit ? 'تعديل السيارة' : 'سيارة جديدة'" subtitle="بيانات المركبة والمواصفات">
      <template #actions>
        <v-btn variant="text" prepend-icon="mdi-arrow-right" :to="{ name: 'cars' }">رجوع</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <v-form v-model="valid" @submit.prevent="save">
      <v-card class="mb-4">
        <v-card-title class="text-subtitle-1">البيانات الأساسية</v-card-title>
        <v-card-text>
          <v-row dense>
            <v-col cols="12" md="3"><v-text-field v-model="form.brand" label="الماركة *" :rules="[rules.required]" /></v-col>
            <v-col cols="12" md="3"><v-text-field v-model="form.model" label="الموديل *" :rules="[rules.required]" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model.number="form.year" type="number" label="السنة *" :rules="[rules.required, rules.year]" /></v-col>
            <v-col cols="6" md="2">
              <v-select
                v-model="form.statusId"
                :items="statuses.map((s) => ({ value: s.id, title: s.name }))"
                label="حالة السيارة *"
                :rules="[rules.required]"
              />
            </v-col>
            <v-col cols="6" md="2"><v-text-field v-model="form.exteriorColor" label="اللون الخارجي" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model="form.interiorColor" label="اللون الداخلي" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model.number="form.sellingPrice" type="number" label="سعر البيع" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model="form.listingCurrencyCode" label="عملة السعر" placeholder="LYD" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model="form.vinNumber" label="رقم VIN" :rules="[rules.vin]" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model.number="form.numberOfSeats" type="number" label="المقاعد" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model="form.mileage" type="number" label="المسافة المقطوعة" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model="form.mileageUnit" label="وحدة المسافة" placeholder="km" /></v-col>
          </v-row>
        </v-card-text>
      </v-card>

      <v-card class="mb-4">
        <v-card-title class="text-subtitle-1">المواصفات</v-card-title>
        <v-card-text>
          <v-row dense>
            <v-col cols="6" md="2"><v-text-field v-model="form.transmission" label="ناقل الحركة" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model="form.fuelType" label="نوع الوقود" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model.number="form.engineSize" type="number" label="سعة المحرك" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model="form.bodyType" label="نوع الهيكل" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model="form.bodyCondition" label="حالة الهيكل" /></v-col>
            <v-col cols="6" md="2"><v-text-field v-model="form.condition" label="الحالة العامة" /></v-col>
            <v-col cols="12" md="6"><v-textarea v-model="form.specs" label="مواصفات إضافية" rows="2" /></v-col>
            <v-col cols="6" md="2"><v-switch v-model="form.hasLicense" label="ترخيص" color="primary" hide-details /></v-col>
            <v-col cols="6" md="2"><v-switch v-model="form.hasInsurance" label="تأمين" color="primary" hide-details /></v-col>
            <v-col cols="6" md="2"><v-switch v-model="form.hasCustomsClearance" label="تخليص جمركي" color="primary" hide-details /></v-col>
            <v-col cols="6" md="3"><v-text-field v-model="form.paymentMethod" label="طريقة الدفع" /></v-col>
          </v-row>
        </v-card-text>
        <v-card-actions class="px-4 pb-4">
          <v-btn type="submit" color="primary" :loading="saving" prepend-icon="mdi-content-save">
            {{ isEdit ? 'حفظ التعديلات' : 'إنشاء السيارة' }}
          </v-btn>
        </v-card-actions>
      </v-card>
    </v-form>

    <v-card v-if="isEdit && auth.can('CarsEdit')" class="mb-4">
      <v-card-title class="text-subtitle-1">حالة الإعلان</v-card-title>
      <v-card-text>
        <div class="d-flex align-center ga-2 flex-wrap">
          <v-chip color="primary" variant="tonal">الحالة الحالية: {{ LISTING_STATUS[0] }}</v-chip>
          <v-btn
            v-for="target in [1, 2, 3]"
            :key="target"
            size="small"
            variant="tonal"
            :color="target === 1 ? 'success' : target === 2 ? 'warning' : 'info'"
            @click="confirmStatus = target"
          >
            {{ LISTING_STATUS[target] }}
          </v-btn>
        </div>
      </v-card-text>
    </v-card>

    <v-card v-if="isEdit">
      <v-card-title class="text-subtitle-1">الصور</v-card-title>
      <v-card-text>
        <v-row dense class="mb-2">
          <v-col cols="12" md="8">
            <v-text-field v-model="newImageUrl" label="رابط الصورة" prepend-inner-icon="mdi-image-outline" density="compact" hide-details />
          </v-col>
          <v-col cols="12" md="2" class="d-flex align-center">
            <v-btn color="primary" prepend-icon="mdi-plus" :disabled="!newImageUrl.trim()" @click="addImage">إضافة صورة</v-btn>
          </v-col>
        </v-row>
        <div class="text-medium-emphasis text-body-2 mb-2">أضف روابط الصور (تخزين الكائنات — روابط مطلقة).</div>
        <v-table v-if="images.length" density="compact">
          <thead>
            <tr><th>الرابط</th><th>أساسي</th><th>الترتيب</th><th></th></tr>
          </thead>
          <tbody>
            <tr v-for="img in images" :key="img.id">
              <td class="text-truncate" style="max-width: 420px">{{ img.imageUrl }}</td>
              <td><v-icon v-if="img.isPrimary" icon="mdi-star" color="secondary" /></td>
              <td>{{ img.sortOrder }}</td>
              <td>
                <v-btn v-if="!img.isPrimary" size="x-small" variant="text" @click="makePrimary(img.id)">تعيين كأساسي</v-btn>
                <v-btn size="x-small" variant="text" color="error" @click="removeImage(img.id)">حذف</v-btn>
              </td>
            </tr>
          </tbody>
        </v-table>
      </v-card-text>
    </v-card>

    <ConfirmDialog
      :model-value="confirmStatus !== null"
      title="تغيير حالة الإعلان"
      :message="confirmStatus !== null ? `تأكيد تغيير الحالة إلى «${LISTING_STATUS[confirmStatus]}»؟` : ''"
      confirm-text="تغيير"
      @confirm="applyStatus"
      @update:model-value="(v: boolean) => { if (!v) confirmStatus = null; }"
    />
  </div>
</template>
