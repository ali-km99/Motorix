<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiDelete, apiGet, apiPost } from '../../core/api/client';
import type { CarDto, ContactSubmission, PagedResult, ShareDto } from '../../core/api/types';
import { useAuthStore } from '../../core/auth/store';
import { formatDateTime } from '../../shared/utils/format';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';
import ConfirmDialog from '../../shared/components/ConfirmDialog.vue';

const auth = useAuthStore();
const cars = ref<CarDto[]>([]);
const carId = ref<number | null>(null);
const shares = ref<ShareDto[]>([]);
const loading = ref(false);
const error = ref<unknown>(null);

const createDialog = ref(false);
const saving = ref(false);
const form = ref({ contactAddress: '', expiresAt: '' as string });

const revokeTarget = ref<ShareDto | null>(null);
const contactsTarget = ref<ShareDto | null>(null);
const contacts = ref<ContactSubmission[]>([]);
const contactsDialog = ref(false);

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    const page = await apiGet<PagedResult<CarDto>>('/api/v1/cars', { page: 1, pageSize: 50 });
    cars.value = page.items;
    if (carId.value) {
      shares.value = await apiGet<ShareDto[]>(`/api/v1/cars/${carId.value}/shares`);
    }
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

function shareUrl(share: ShareDto): string {
  return `${window.location.origin}${share.path}`;
}

function copyLink(share: ShareDto): void {
  void navigator.clipboard?.writeText(shareUrl(share));
}

async function save(): Promise<void> {
  saving.value = true;
  error.value = null;
  try {
    await apiPost(`/api/v1/cars/${carId.value}/shares`, {
      contactAddress: form.value.contactAddress || null,
      expiresAt: form.value.expiresAt || null,
    }, true);
    createDialog.value = false;
    await load();
  } catch (e) {
    error.value = e;
  } finally {
    saving.value = false;
  }
}

async function revoke(): Promise<void> {
  if (!revokeTarget.value) {
    return;
  }
  try {
    await apiDelete(`/api/v1/shares/${revokeTarget.value.id}`);
    revokeTarget.value = null;
    await load();
  } catch (e) {
    error.value = e;
  }
}

async function showContacts(share: ShareDto): Promise<void> {
  error.value = null;
  try {
    contacts.value = await apiGet<ContactSubmission[]>(`/api/v1/shares/${share.id}/contacts`);
    contactsTarget.value = share;
    contactsDialog.value = true;
  } catch (e) {
    error.value = e;
  }
}

onMounted(() => void load());
</script>

<template>
  <div>
    <PageHeader title="إدارة المشاركات" subtitle="روابط مشاركة خاصة للسيارات — صلاحية SharingManage">
      <template #actions>
        <v-btn color="primary" prepend-icon="mdi-plus" :disabled="!carId" @click="createDialog = true">رابط مشاركة جديد</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <v-card class="mb-4">
      <v-card-text>
        <v-row dense>
          <v-col cols="12" md="5">
            <v-select
              v-model="carId"
              :items="cars.map((c) => ({ value: c.id, title: `#${c.id} ${c.brand} ${c.model} ${c.year}` }))"
              label="اختر السيارة"
              hide-details
              @update:model-value="load"
            />
          </v-col>
        </v-row>
      </v-card-text>
    </v-card>

    <v-card>
      <v-card-text>
        <v-data-table
          :headers="[
            { title: 'الرابط', key: 'path', sortable: false },
            { title: 'جهة التواصل', key: 'contactAddress', sortable: false },
            { title: 'المشاهدات', key: 'viewsCount', sortable: false },
            { title: 'ينتهي', key: 'expiresAt', sortable: false },
            { title: 'الحالة', key: 'isActive', sortable: false },
            { title: '', key: 'actions', sortable: false, align: 'end' },
          ]"
          :items="shares"
          :loading="loading"
          item-value="id"
          hover
        >
          <template #item.path="{ item }">
            <code class="text-caption">{{ shareUrl(item as ShareDto) }}</code>
          </template>
          <template #item.expiresAt="{ item }">{{ formatDateTime((item as ShareDto).expiresAt) }}</template>
          <template #item.isActive="{ item }">
            <v-chip size="small" :color="(item as ShareDto).isActive ? 'success' : 'default'" variant="tonal">
              {{ (item as ShareDto).isActive ? 'فعّال' : 'موقوف' }}
            </v-chip>
          </template>
          <template #item.actions="{ item }">
            <v-btn size="small" variant="text" prepend-icon="mdi-content-copy" @click="copyLink(item as ShareDto)">نسخ</v-btn>
            <v-btn size="small" variant="text" prepend-icon="mdi-email-outline" @click="showContacts(item as ShareDto)">الطلبات</v-btn>
            <v-btn v-if="(item as ShareDto).isActive && auth.can('SharingManage')" size="small" variant="text" color="error" @click="revokeTarget = item as ShareDto">
              إيقاف
            </v-btn>
          </template>
        </v-data-table>
        <div v-if="!shares.length" class="text-medium-emphasis text-center py-8">اختر سيارة ثم أنشئ رابط مشاركة</div>
      </v-card-text>
    </v-card>

    <!-- إنشاء -->
    <v-dialog v-model="createDialog" max-width="480">
      <v-card>
        <v-card-title>رابط مشاركة جديد</v-card-title>
        <v-card-text>
          <v-text-field v-model="form.contactAddress" label="جهة التواصل (هاتف/واتساب)" class="mb-2" />
          <v-text-field v-model="form.expiresAt" type="date" label="تاريخ الانتهاء (اختياري)" />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="createDialog = false">إلغاء</v-btn>
          <v-btn color="primary" :loading="saving" @click="save">إنشاء</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- طلبات التواصل -->
    <v-dialog v-model="contactsDialog" max-width="560">
      <v-card>
        <v-card-title>طلبات التواصل — {{ contactsTarget?.path }}</v-card-title>
        <v-card-text>
          <v-list v-if="contacts.length">
            <v-list-item v-for="(contact, index) in contacts" :key="index">
              <v-list-item-title>{{ contact.name }} — {{ contact.phone }}</v-list-item-title>
              <v-list-item-subtitle class="text-wrap">{{ contact.message }}</v-list-item-subtitle>
              <template #append>
                <span class="text-caption text-medium-emphasis">{{ formatDateTime(contact.submittedAt) }}</span>
              </template>
            </v-list-item>
          </v-list>
          <div v-else class="text-medium-emphasis text-center py-6">لا توجد طلبات بعد</div>
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="contactsDialog = false">إغلاق</v-btn></v-card-actions>
      </v-card>
    </v-dialog>

    <ConfirmDialog
      :model-value="revokeTarget !== null"
      title="إيقاف رابط المشاركة"
      :message="`تأكيد إيقاف «${revokeTarget?.path}»؟ لن يتمكن أحد من فتحه بعدها.`"
      confirm-text="إيقاف"
      confirm-color="error"
      @confirm="revoke"
      @update:model-value="(v: boolean) => { if (!v) revokeTarget = null; }"
    />
  </div>
</template>
