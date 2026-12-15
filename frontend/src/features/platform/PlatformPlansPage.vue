<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiGet, apiPost, apiPut } from '../../core/api/client';
import type { FeatureDto, PlanDto, PlanFeatureValueDto } from '../../core/api/types';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';

const plans = ref<PlanDto[]>([]);
const features = ref<FeatureDto[]>([]);
const loading = ref(false);
const error = ref<unknown>(null);

const planDialog = ref(false);
const featureDialog = ref(false);
const saving = ref(false);
const planForm = ref({ code: '', name: '' });
const featureForm = ref({ code: '', name: '', type: 1 });

const featuresDialog = ref(false);
const selectedPlan = ref<PlanDto | null>(null);
const featureValues = ref<PlanFeatureValueDto[]>([]);

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    [plans.value, features.value] = await Promise.all([
      apiGet<PlanDto[]>('/api/v1/platform/plans'),
      apiGet<FeatureDto[]>('/api/v1/platform/features'),
    ]);
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

async function savePlan(): Promise<void> {
  saving.value = true;
  error.value = null;
  try {
    await apiPost('/api/v1/platform/plans', planForm.value, true);
    planDialog.value = false;
    planForm.value = { code: '', name: '' };
    await load();
  } catch (e) {
    error.value = e;
  } finally {
    saving.value = false;
  }
}

async function saveFeature(): Promise<void> {
  saving.value = true;
  error.value = null;
  try {
    await apiPost('/api/v1/platform/features', featureForm.value, true);
    featureDialog.value = false;
    featureForm.value = { code: '', name: '', type: 1 };
    await load();
  } catch (e) {
    error.value = e;
  } finally {
    saving.value = false;
  }
}

async function openPlanFeatures(plan: PlanDto): Promise<void> {
  selectedPlan.value = plan;
  error.value = null;
  try {
    featureValues.value = await apiGet<PlanFeatureValueDto[]>(`/api/v1/platform/plans/${plan.id}/features`);
    featuresDialog.value = true;
  } catch (e) {
    error.value = e;
  }
}

function toggleFeature(feature: FeatureDto, on: boolean): void {
  const existing = featureValues.value.find((f) => f.featureCode === feature.code);
  if (existing) {
    existing.booleanValue = on;
  } else {
    featureValues.value.push({ featureCode: feature.code, type: feature.type, booleanValue: on, numericValue: -1 });
  }
}

function isOn(code: string): boolean {
  return featureValues.value.find((f) => f.featureCode === code)?.booleanValue ?? false;
}

function numericOf(code: string): number {
  return featureValues.value.find((f) => f.featureCode === code)?.numericValue ?? -1;
}

function setNumeric(code: string, value: number): void {
  const existing = featureValues.value.find((f) => f.featureCode === code);
  if (existing) {
    existing.numericValue = value;
  } else {
    const feature = features.value.find((f) => f.code === code);
    featureValues.value.push({ featureCode: code, type: feature?.type ?? 1, booleanValue: true, numericValue: value });
  }
}

async function savePlanFeatures(): Promise<void> {
  if (!selectedPlan.value) {
    return;
  }
  saving.value = true;
  error.value = null;
  try {
    // العقد: الشبكة تُستبدل بالكامل — صف لكل ميزة في الكتالوج، −1 = غير محدود.
    const fullGrid = features.value.map((feature) => {
      const row = featureValues.value.find((f) => f.featureCode === feature.code);
      return {
        featureCode: feature.code,
        type: feature.type,
        booleanValue: row?.booleanValue ?? false,
        numericValue: feature.type === 2 ? row?.numericValue ?? -1 : -1,
      };
    });
    await apiPut(`/api/v1/platform/plans/${selectedPlan.value.id}/features`, { features: fullGrid });
    featuresDialog.value = false;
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
    <PageHeader title="الخطط والميزات" subtitle="شبكة الميزات الديناميكية — أعلام منطقية وحدود عددية (−1 = غير محدود)">
      <template #actions>
        <v-btn variant="tonal" prepend-icon="mdi-plus" @click="featureDialog = true">ميزة</v-btn>
        <v-btn color="primary" prepend-icon="mdi-plus" @click="planDialog = true">خطة</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <v-row>
      <v-col cols="12" md="6">
        <v-card>
          <v-card-title class="text-subtitle-1">الخطط</v-card-title>
          <v-card-text>
            <v-table density="compact">
              <thead>
                <tr><th>الخطة</th><th>الكود</th><th>الحالة</th><th></th></tr>
              </thead>
              <tbody>
                <tr v-for="plan in plans" :key="plan.id">
                  <td class="font-weight-medium">{{ plan.name }}</td>
                  <td><code>{{ plan.code }}</code></td>
                  <td>
                    <v-chip size="x-small" :color="plan.isActive ? 'success' : 'default'" variant="tonal">
                      {{ plan.isActive ? 'نشطة' : 'معطلة' }}
                    </v-chip>
                  </td>
                  <td class="text-end">
                    <v-btn size="x-small" variant="tonal" color="primary" @click="openPlanFeatures(plan)">ضبط الميزات</v-btn>
                  </td>
                </tr>
              </tbody>
            </v-table>
          </v-card-text>
        </v-card>
      </v-col>

      <v-col cols="12" md="6">
        <v-card>
          <v-card-title class="text-subtitle-1">الميزات المتاحة</v-card-title>
          <v-card-text>
            <v-table density="compact">
              <thead>
                <tr><th>الكود</th><th>الاسم</th><th>النوع</th></tr>
              </thead>
              <tbody>
                <tr v-for="feature in features" :key="feature.id">
                  <td><code>{{ feature.code }}</code></td>
                  <td>{{ feature.name }}</td>
                  <td>{{ feature.type === 1 ? 'علم (bool)' : 'حد عددي' }}</td>
                </tr>
              </tbody>
            </v-table>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>

    <!-- خطة جديدة -->
    <v-dialog v-model="planDialog" max-width="440">
      <v-card>
        <v-card-title>خطة جديدة</v-card-title>
        <v-card-text>
          <v-text-field v-model="planForm.code" label="الكود (مثال: basic)" class="mb-2" />
          <v-text-field v-model="planForm.name" label="الاسم" />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="planDialog = false">إلغاء</v-btn>
          <v-btn color="primary" :loading="saving" @click="savePlan">إنشاء</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- ميزة جديدة -->
    <v-dialog v-model="featureDialog" max-width="440">
      <v-card>
        <v-card-title>ميزة جديدة</v-card-title>
        <v-card-text>
          <v-text-field v-model="featureForm.code" label="الكود (مثال: MAX_CARS)" class="mb-2" />
          <v-text-field v-model="featureForm.name" label="الاسم" class="mb-2" />
          <v-select
            v-model="featureForm.type"
            :items="[{ value: 1, title: 'علم (bool)' }, { value: 2, title: 'حد عددي' }]"
            label="النوع"
          />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="featureDialog = false">إلغاء</v-btn>
          <v-btn color="primary" :loading="saving" @click="saveFeature">إنشاء</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- ضبط ميزات الخطة -->
    <v-dialog v-model="featuresDialog" max-width="560">
      <v-card>
        <v-card-title>ميزات الخطة — {{ selectedPlan?.name }}</v-card-title>
        <v-card-text>
          <v-table density="compact">
            <thead>
              <tr><th>الميزة</th><th>النوع</th><th>القيمة</th></tr>
            </thead>
            <tbody>
              <tr v-for="feature in features" :key="feature.id">
                <td><code>{{ feature.code }}</code></td>
                <td>{{ feature.type === 1 ? 'علم' : 'حد عددي' }}</td>
                <td>
                  <v-switch
                    v-if="feature.type === 1"
                    :model-value="isOn(feature.code)"
                    color="primary"
                    density="compact"
                    hide-details
                    @update:model-value="(v: boolean | null) => toggleFeature(feature, v ?? false)"
                  />
                  <v-text-field
                    v-else
                    :model-value="numericOf(feature.code)"
                    type="number"
                    density="compact"
                    hide-details
                    style="max-width: 130px"
                    hint="−1 = غير محدود"
                    persistent-hint
                    @update:model-value="(v: string) => setNumeric(feature.code, Number(v))"
                  />
                </td>
              </tr>
            </tbody>
          </v-table>
          <div class="text-caption text-medium-emphasis mt-2">الشبكة تُستبدل بالكامل عند الحفظ (تُنفَّذ على الميزات المضبوطة فقط).</div>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="featuresDialog = false">إلغاء</v-btn>
          <v-btn color="primary" :loading="saving" @click="savePlanFeatures">حفظ الشبكة</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
