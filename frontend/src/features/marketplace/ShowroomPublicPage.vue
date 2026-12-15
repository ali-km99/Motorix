<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { useRoute } from 'vue-router';
import { apiGet, apiPost } from '../../core/api/client';
import type {
  CreateReviewRequest,
  PublicCarItem,
  PublicShowroomDetails,
  PagedResult,
  ReviewDto,
} from '../../core/api/types';
import { useAuthStore } from '../../core/auth/store';
import { formatDate } from '../../shared/utils/format';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PublicCarCard from './PublicCarCard.vue';

const route = useRoute();
const auth = useAuthStore();
const slug = computed(() => String(route.params.slug));

const details = ref<PublicShowroomDetails | null>(null);
const cars = ref<PublicCarItem[]>([]);
const reviews = ref<ReviewDto[]>([]);
const reviewsTotal = ref(0);
const reviewsPage = ref(1);
const loading = ref(false);
const error = ref<unknown>(null);

const reviewForm = ref<CreateReviewRequest>({ rating: 5, comment: '' });
const reviewSaving = ref(false);
const reviewSent = ref(false);
const replyTarget = ref<ReviewDto | null>(null);
const replyText = ref('');

const canReply = computed(() => auth.isAuthenticated && (auth.me?.role === 'Owner' || auth.me?.role === 'Staff'));

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    const [shopDetails, carsPage, reviewsPageResult] = await Promise.all([
      apiGet<PublicShowroomDetails>(`/api/v1/marketplace/showrooms/${encodeURIComponent(slug.value)}`),
      apiGet<PagedResult<PublicCarItem>>('/api/v1/marketplace/cars', { showroom: slug.value, page: 1, pageSize: 12 }),
      apiGet<PagedResult<ReviewDto>>(`/api/v1/marketplace/showrooms/${encodeURIComponent(slug.value)}/reviews`, { page: 1, pageSize: 10 }),
    ]);
    details.value = shopDetails;
    cars.value = carsPage.items;
    reviews.value = reviewsPageResult.items;
    reviewsTotal.value = reviewsPageResult.totalCount;
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

async function loadReviews(): Promise<void> {
  try {
    const result = await apiGet<PagedResult<ReviewDto>>(`/api/v1/marketplace/showrooms/${encodeURIComponent(slug.value)}/reviews`, {
      page: reviewsPage.value,
      pageSize: 10,
    });
    reviews.value = result.items;
    reviewsTotal.value = result.totalCount;
  } catch (e) {
    error.value = e;
  }
}

async function submitReview(): Promise<void> {
  reviewSaving.value = true;
  error.value = null;
  try {
    await apiPost(`/api/v1/marketplace/showrooms/${encodeURIComponent(slug.value)}/reviews`, reviewForm.value, true);
    reviewSent.value = true;
    reviewForm.value = { rating: 5, comment: '' };
    await loadReviews();
  } catch (e) {
    error.value = e;
  } finally {
    reviewSaving.value = false;
  }
}

async function submitReply(): Promise<void> {
  if (!replyTarget.value || !replyText.value.trim()) {
    return;
  }
  try {
    await apiPost(`/api/v1/marketplace/reviews/${replyTarget.value.id}/reply`, { reply: replyText.value.trim() }, true);
    replyTarget.value = null;
    replyText.value = '';
    await loadReviews();
  } catch (e) {
    error.value = e;
  }
}

onMounted(() => void load());
</script>

<template>
  <v-container class="py-8">
    <ErrorBanner :error="error" />

    <template v-if="details">
      <!-- الغلاف -->
      <v-sheet rounded="xl" class="mb-6" color="navy-dark">
        <v-img :src="details.coverUrl ?? undefined" height="220" cover gradient="to top, rgba(12,21,38,.92), rgba(12,21,38,.35)">
          <div class="pa-6 d-flex align-center ga-4" style="height: 100%; align-items: flex-end">
            <v-avatar size="72">
              <v-img :src="details.showroom.logoUrl ?? undefined">
                <template #placeholder><v-icon icon="mdi-store" size="40" /></template>
              </v-img>
            </v-avatar>
            <div class="flex-grow-1">
              <div class="d-flex align-center ga-2">
                <h1 class="text-h5 font-weight-bold">{{ details.showroom.name }}</h1>
                <v-chip v-if="details.showroom.verified" size="small" color="secondary" prepend-icon="mdi-check-decagram">موثّق</v-chip>
              </div>
              <div class="text-medium-emphasis">
                <v-icon icon="mdi-map-marker" size="14" /> {{ details.address ?? details.showroom.city ?? '—' }}
                <span v-if="details.workingHours"> · <v-icon icon="mdi-clock-outline" size="14" /> {{ details.workingHours }}</span>
              </div>
            </div>
            <div class="text-center">
              <v-rating :model-value="Number(details.showroom.averageRating)" color="secondary" half-increments readonly size="20" />
              <div class="text-caption">{{ details.showroom.reviewCount }} مراجعة</div>
            </div>
          </div>
        </v-img>
      </v-sheet>

      <v-row class="mb-2">
        <v-col cols="12" md="8">
          <p v-if="details.description" class="text-body-1 mb-4">{{ details.description }}</p>

          <!-- سيارات المعرض -->
          <h2 class="text-h6 font-weight-bold mb-3">سيارات المعرض ({{ cars.length }})</h2>
          <v-row>
            <v-col v-for="car in cars" :key="car.slug" cols="12" sm="6">
              <PublicCarCard :car="car" />
            </v-col>
          </v-row>
          <div v-if="!cars.length" class="text-medium-emphasis py-6">لا توجد سيارات منشورة حالياً</div>
        </v-col>

        <!-- التواصل -->
        <v-col cols="12" md="4">
          <v-card class="mb-4">
            <v-card-title class="text-subtitle-1">تواصل مع المعرض</v-card-title>
            <v-card-text class="d-flex flex-column ga-2">
              <v-btn v-if="details.phone" color="primary" variant="tonal" prepend-icon="mdi-phone" :href="`tel:${details.phone}`">اتصال</v-btn>
              <v-btn v-if="details.email" variant="tonal" prepend-icon="mdi-email" :href="`mailto:${details.email}`">بريد إلكتروني</v-btn>
            </v-card-text>
          </v-card>

          <!-- المراجعات -->
          <v-card>
            <v-card-title class="text-subtitle-1">التقييمات والمراجعات</v-card-title>
            <v-card-text>
              <v-list>
                <v-list-item v-for="review in reviews" :key="review.id">
                  <v-list-item-title class="d-flex align-center ga-2">
                    <v-rating :model-value="review.rating" color="secondary" density="compact" readonly size="16" />
                    <span class="text-caption text-medium-emphasis">{{ formatDate(review.createdAt) }}</span>
                  </v-list-item-title>
                  <v-list-item-subtitle v-if="review.comment" class="text-wrap">{{ review.comment }}</v-list-item-subtitle>
                  <div v-if="review.dealerReply" class="text-caption mt-1 pa-2 rounded bg-blue-grey-darken-3">
                    <strong>رد المعرض:</strong> {{ review.dealerReply }}
                  </div>
                  <template #append>
                    <v-btn
                      v-if="canReply && !review.dealerReply"
                      size="x-small"
                      variant="text"
                      @click="replyTarget = review; replyText = ''"
                    >
                      رد
                    </v-btn>
                  </template>
                </v-list-item>
              </v-list>

              <v-pagination
                v-if="reviewsTotal > 10"
                :model-value="reviewsPage"
                :length="Math.ceil(reviewsTotal / 10)"
                size="small"
                rounded="circle"
                class="mt-2"
                @update:model-value="(p: number) => { reviewsPage = p; loadReviews(); }"
              />

              <v-divider class="my-4" />

              <!-- إضافة مراجعة -->
              <template v-if="auth.isAuthenticated">
                <div class="text-subtitle-2 mb-2">{{ reviewSent ? 'شكراً لمراجعتك!' : 'أضف مراجعتك' }}</div>
                <v-rating v-model="reviewForm.rating" color="secondary" density="compact" class="mb-2" />
                <v-textarea v-model="reviewForm.comment" label="تعليقك (اختياري)" rows="2" density="compact" class="mb-2" />
                <v-btn color="primary" variant="tonal" :loading="reviewSaving" @click="submitReview">إرسال المراجعة</v-btn>
              </template>
              <div v-else class="text-caption text-medium-emphasis">
                <router-link :to="{ name: 'login' }">سجّل الدخول</router-link> لإضافة مراجعة.
              </div>
            </v-card-text>
          </v-card>
        </v-col>
      </v-row>

      <!-- رد المعرض -->
      <v-dialog :model-value="replyTarget !== null" max-width="480" @update:model-value="(v: boolean) => { if (!v) replyTarget = null; }">
        <v-card>
          <v-card-title>الرد على المراجعة</v-card-title>
          <v-card-text>
            <v-textarea v-model="replyText" label="الرد *" rows="3" />
          </v-card-text>
          <v-card-actions>
            <v-spacer />
            <v-btn variant="text" @click="replyTarget = null">إلغاء</v-btn>
            <v-btn color="primary" @click="submitReply">إرسال الرد</v-btn>
          </v-card-actions>
        </v-card>
      </v-dialog>
    </template>
  </v-container>
</template>
