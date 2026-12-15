<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { useRoute } from 'vue-router';
import { apiGet, apiPost } from '../../core/api/client';
import type { PublicCarDetails, SubmitReportRequest } from '../../core/api/types';
import { money, formatDate } from '../../shared/utils/format';
import { trackEvent, whatsappLink, EVENT_VIEW, EVENT_CONTACT, EVENT_WHATSAPP } from './trackEvent';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';

const route = useRoute();
const slug = computed(() => String(route.params.slug));
const details = ref<PublicCarDetails | null>(null);
const loading = ref(false);
const error = ref<unknown>(null);
const galleryIndex = ref(0);

const reportDialog = ref(false);
const reportSaving = ref(false);
const reportSent = ref(false);
const reportForm = ref<SubmitReportRequest>({ reason: 0, details: '', reporterPhone: '', reporterEmail: '' });

const REPORT_REASONS = [
  { value: 0, title: 'معلومات مضللة' },
  { value: 1, title: 'سعر غير حقيقي' },
  { value: 2, title: 'سيارة مباعة/غير متاحة' },
  { value: 3, title: 'محتوى غير لائق' },
  { value: 4, title: 'أخرى' },
];

const qrUrl = computed(() => `/api/v1/marketplace/qr/cars/${encodeURIComponent(slug.value)}?format=svg`);

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    details.value = await apiGet<PublicCarDetails>(`/api/v1/marketplace/cars/${encodeURIComponent(slug.value)}`);
    trackEvent(slug.value, EVENT_VIEW);
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

function onContact(): void {
  trackEvent(slug.value, EVENT_CONTACT);
}

function onWhatsapp(): void {
  trackEvent(slug.value, EVENT_WHATSAPP);
}

async function submitReport(): Promise<void> {
  reportSaving.value = true;
  error.value = null;
  try {
    await apiPost(`/api/v1/marketplace/cars/${encodeURIComponent(slug.value)}/reports`, reportForm.value, true);
    reportSent.value = true;
    reportDialog.value = false;
  } catch (e) {
    error.value = e;
  } finally {
    reportSaving.value = false;
  }
}

onMounted(() => void load());
</script>

<template>
  <v-container class="py-8">
    <ErrorBanner :error="error" />

    <template v-if="details">
      <v-row>
        <!-- المعرض -->
        <v-col cols="12" md="8">
          <v-card class="mb-4">
            <v-carousel v-if="details.images.length" v-model="galleryIndex" height="420" hide-delimiter-background show-arrows="hover">
              <v-carousel-item v-for="(image, index) in details.images" :key="index" :src="image" cover />
            </v-carousel>
            <v-img v-else height="420" :src="details.car.imageUrl ?? undefined" cover>
              <template #placeholder>
                <div class="d-flex align-center justify-center fill-height bg-navy-dark">
                  <v-icon icon="mdi-car" size="72" color="grey-darken-1" />
                </div>
              </template>
            </v-img>
          </v-card>

          <v-card>
            <v-card-item>
              <v-card-title class="text-h5 font-weight-bold">
                {{ details.car.brand }} {{ details.car.model }} — {{ details.car.year }}
              </v-card-title>
              <v-card-subtitle>
                <v-chip v-if="details.car.showroomVerified" size="small" color="secondary" class="me-2" prepend-icon="mdi-check-decagram">معرض موثّق</v-chip>
                نُشرت {{ formatDate(details.car.publishedAt) }} · {{ details.car.viewsCount }} مشاهدة
              </v-card-subtitle>
            </v-card-item>
            <v-card-text>
              <div class="text-h4 gold-text font-weight-bold mb-4">{{ money(details.car.sellingPrice, details.car.listingCurrencyCode) }}</div>
              <v-table density="compact">
                <tbody>
                  <tr><td>اللون الخارجي</td><td class="text-start">{{ details.car.exteriorColor ?? '—' }}</td></tr>
                  <tr><td>اللون الداخلي</td><td class="text-start">{{ details.interiorColor ?? '—' }}</td></tr>
                  <tr><td>ناقل الحركة</td><td class="text-start">{{ details.car.transmission ?? '—' }}</td></tr>
                  <tr><td>الوقود</td><td class="text-start">{{ details.car.fuelType ?? '—' }}</td></tr>
                  <tr><td>نوع الهيكل</td><td class="text-start">{{ details.car.bodyType ?? '—' }}</td></tr>
                  <tr><td>سعة المحرك</td><td class="text-start">{{ details.engineSize ?? '—' }}</td></tr>
                  <tr><td>المقاعد</td><td class="text-start">{{ details.numberOfSeats ?? '—' }}</td></tr>
                  <tr><td>المسافة المقطوعة</td><td class="text-start">{{ details.car.mileage !== null ? `${details.car.mileage} ${details.car.mileageUnit ?? ''}` : '—' }}</td></tr>
                  <tr><td>الحالة</td><td class="text-start">{{ details.car.condition ?? '—' }}</td></tr>
                  <tr><td>حالة الهيكل</td><td class="text-start">{{ details.bodyCondition ?? '—' }}</td></tr>
                  <tr>
                    <td>الوثائق</td>
                    <td class="text-start">
                      <v-chip v-if="details.car.hasLicense" size="x-small" color="success" class="me-1">ترخيص</v-chip>
                      <v-chip v-if="details.car.hasInsurance" size="x-small" color="info" class="me-1">تأمين</v-chip>
                      <v-chip v-if="details.car.hasCustomsClearance" size="x-small" color="primary">تخليص</v-chip>
                      <span v-if="!details.car.hasLicense && !details.car.hasInsurance && !details.car.hasCustomsClearance">—</span>
                    </td>
                  </tr>
                  <tr v-if="details.specs"><td>مواصفات</td><td class="text-start">{{ details.specs }}</td></tr>
                </tbody>
              </v-table>
            </v-card-text>
            <v-card-actions class="px-4 pb-4 flex-wrap ga-2">
              <v-btn
                v-if="details.showroomPhone"
                color="primary"
                prepend-icon="mdi-phone"
                :href="`tel:${details.showroomPhone}`"
                @click="onContact"
              >
                اتصال
              </v-btn>
              <v-btn
                v-if="details.showroomPhone"
                color="success"
                prepend-icon="mdi-whatsapp"
                :href="whatsappLink(details.showroomPhone)"
                target="_blank"
                @click="onWhatsapp"
              >
                واتساب
              </v-btn>
              <v-btn v-if="details.showroomEmail" variant="tonal" prepend-icon="mdi-email" :href="`mailto:${details.showroomEmail}`" @click="onContact">
                بريد
              </v-btn>
              <v-btn
                variant="text"
                color="error"
                prepend-icon="mdi-alert-outline"
                @click="reportDialog = true; reportSent = false"
              >
                بلاغ عن الإعلان
              </v-btn>
            </v-card-actions>
          </v-card>
        </v-col>

        <!-- المعرض + QR -->
        <v-col cols="12" md="4">
          <v-card class="mb-4">
            <v-card-text class="text-center">
              <v-avatar size="72" class="mb-2">
                <v-img :src="details.showroomLogoUrl ?? undefined">
                  <template #placeholder><v-icon icon="mdi-store" size="40" /></template>
                </v-img>
              </v-avatar>
              <div class="text-h6 font-weight-bold">{{ details.car.showroomName }}</div>
              <div class="text-medium-emphasis text-body-2">
                <v-icon icon="mdi-map-marker" size="14" /> {{ details.showroomAddress ?? details.car.showroomCity ?? '—' }}
              </div>
              <div v-if="details.showroomWorkingHours" class="text-caption text-medium-emphasis mt-1">
                <v-icon icon="mdi-clock-outline" size="14" /> {{ details.showroomWorkingHours }}
              </div>
              <v-btn
                class="mt-3"
                variant="tonal"
                color="primary"
                prepend-icon="mdi-store-outline"
                :to="{ name: 'showroom-public', params: { slug: details.car.showroomSlug } }"
                :disabled="!details.car.showroomSlug"
              >
                صفحة المعرض
              </v-btn>
            </v-card-text>
          </v-card>

          <v-card>
            <v-card-title class="text-subtitle-1">شارك السيارة (QR)</v-card-title>
            <v-card-text class="text-center">
              <v-img :src="qrUrl" height="180" contain />
              <div class="text-caption text-medium-emphasis mt-2">امسح الرمز للانتقال إلى الإعلان</div>
            </v-card-text>
          </v-card>
        </v-col>
      </v-row>
    </template>

    <!-- بلاغ -->
    <v-dialog v-model="reportDialog" max-width="520">
      <v-card>
        <v-card-title>البلاغ عن الإعلان</v-card-title>
        <v-card-text>
          <v-alert v-if="reportSent" type="success" variant="tonal" class="mb-3">تم استلام البلاغ — شكراً لك.</v-alert>
          <v-select v-model="reportForm.reason" :items="REPORT_REASONS" label="السبب *" class="mb-2" />
          <v-textarea v-model="reportForm.details" label="التفاصيل" rows="2" class="mb-2" />
          <v-text-field v-model="reportForm.reporterPhone" label="هاتفك (اختياري)" class="mb-2" />
          <v-text-field v-model="reportForm.reporterEmail" label="بريدك (اختياري)" />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="reportDialog = false">إغلاق</v-btn>
          <v-btn color="error" :loading="reportSaving" @click="submitReport">إرسال البلاغ</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </v-container>
</template>
