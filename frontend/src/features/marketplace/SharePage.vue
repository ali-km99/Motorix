<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { useRoute } from 'vue-router';
import { apiGet, apiPost } from '../../core/api/client';
import type { ContactSubmissionRequest, SharePageDto } from '../../core/api/types';
import { money, formatDate } from '../../shared/utils/format';
import { trackEvent, whatsappLink, EVENT_VIEW, EVENT_CONTACT, EVENT_WHATSAPP } from './trackEvent';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';

const route = useRoute();
const token = computed(() => String(route.params.token));
const page = ref<SharePageDto | null>(null);
const loading = ref(false);
const error = ref<unknown>(null);

const form = ref<ContactSubmissionRequest>({ name: '', phone: '', message: '' });
const saving = ref(false);
const sent = ref(false);

const rules = {
  required: (v: unknown) => !!v || 'هذا الحقل مطلوب',
};

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    page.value = await apiGet<SharePageDto>(`/api/v1/marketplace/shares/${encodeURIComponent(token.value)}`);
    trackEvent(page.value.car.car.slug, EVENT_VIEW);
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

async function submit(): Promise<void> {
  saving.value = true;
  error.value = null;
  try {
    await apiPost(`/api/v1/marketplace/shares/${encodeURIComponent(token.value)}/contact`, form.value, true);
    if (page.value) {
      trackEvent(page.value.car.car.slug, EVENT_CONTACT);
    }
    sent.value = true;
  } catch (e) {
    error.value = e;
  } finally {
    saving.value = false;
  }
}

onMounted(() => void load());
</script>

<template>
  <v-container class="py-8" style="max-width: 960px">
    <ErrorBanner :error="error" />

    <template v-if="page">
      <div class="text-center mb-6">
        <div class="text-medium-emphasis text-body-2">مشاركة خاصة عبر Motorix</div>
        <h1 class="text-h4 font-weight-bold mt-1">
          {{ page.car.car.brand }} {{ page.car.car.model }} — {{ page.car.car.year }}
        </h1>
      </div>

      <v-row>
        <v-col cols="12" md="7">
          <v-card>
            <v-img
              height="340"
              cover
              :src="page.car.images[0] ?? page.car.car.imageUrl ?? undefined"
            >
              <template #placeholder>
                <div class="d-flex align-center justify-center fill-height bg-navy-dark">
                  <v-icon icon="mdi-car" size="64" color="grey-darken-1" />
                </div>
              </template>
            </v-img>
            <v-card-text>
              <div class="text-h5 gold-text font-weight-bold mb-3">
                {{ money(page.car.car.sellingPrice, page.car.car.listingCurrencyCode) }}
              </div>
              <v-table density="compact">
                <tbody>
                  <tr><td>اللون</td><td class="text-start">{{ page.car.car.exteriorColor ?? '—' }}</td></tr>
                  <tr><td>ناقل الحركة</td><td class="text-start">{{ page.car.car.transmission ?? '—' }}</td></tr>
                  <tr><td>الوقود</td><td class="text-start">{{ page.car.car.fuelType ?? '—' }}</td></tr>
                  <tr><td>المسافة</td><td class="text-start">{{ page.car.car.mileage !== null ? `${page.car.car.mileage} ${page.car.car.mileageUnit ?? ''}` : '—' }}</td></tr>
                  <tr><td>الحالة</td><td class="text-start">{{ page.car.car.condition ?? '—' }}</td></tr>
                  <tr><td>المعرض</td><td class="text-start">{{ page.car.car.showroomName ?? '—' }}</td></tr>
                  <tr><td>تاريخ النشر</td><td class="text-start">{{ formatDate(page.car.car.publishedAt) }}</td></tr>
                </tbody>
              </v-table>
            </v-card-text>
          </v-card>
        </v-col>

        <v-col cols="12" md="5">
          <v-card class="mb-4">
            <v-card-title class="text-subtitle-1">تواصل مع المُشارك</v-card-title>
            <v-card-text class="d-flex flex-column ga-2">
              <v-btn
                v-if="page.contactAddress"
                color="success"
                prepend-icon="mdi-whatsapp"
                :href="page.contactAddress.startsWith('http') ? page.contactAddress : whatsappLink(page.contactAddress)"
                target="_blank"
                @click="trackEvent(page!.car.car.slug, EVENT_WHATSAPP)"
              >
                واتساب / رابط التواصل
              </v-btn>
              <v-btn v-if="page.car.showroomPhone" color="primary" variant="tonal" prepend-icon="mdi-phone" :href="`tel:${page.car.showroomPhone}`">
                اتصال بالمعرض
              </v-btn>
            </v-card-text>
          </v-card>

          <v-card>
            <v-card-title class="text-subtitle-1">أرسل طلبك</v-card-title>
            <v-card-text>
              <v-alert v-if="sent" type="success" variant="tonal" class="mb-3">تم إرسال طلبك — سيتواصل معك القائم على المشاركة.</v-alert>
              <template v-else>
                <v-text-field v-model="form.name" label="الاسم *" :rules="[rules.required]" class="mb-2" />
                <v-text-field v-model="form.phone" label="الهاتف *" :rules="[rules.required]" class="mb-2" />
                <v-textarea v-model="form.message" label="الرسالة *" :rules="[rules.required]" rows="3" class="mb-2" />
                <v-btn color="primary" block :loading="saving" @click="submit">إرسال</v-btn>
              </template>
            </v-card-text>
          </v-card>
        </v-col>
      </v-row>
    </template>
  </v-container>
</template>
