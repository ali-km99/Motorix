<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiGet, apiPost } from '../../core/api/client';
import type { MaintenanceCenterDto } from '../../core/api/types';
import { useAuthStore } from '../../core/auth/store';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';

const auth = useAuthStore();
const items = ref<MaintenanceCenterDto[]>([]);
const loading = ref(false);
const error = ref<unknown>(null);
const dialog = ref(false);
const saving = ref(false);
const form = ref({ name: '', phone: '', address: '', notes: '' });

const rules = {
  required: (v: unknown) => !!v || 'هذا الحقل مطلوب',
};

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    items.value = await apiGet<MaintenanceCenterDto[]>('/api/v1/finance/maintenance-centers');
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

async function save(): Promise<void> {
  saving.value = true;
  error.value = null;
  try {
    await apiPost('/api/v1/finance/maintenance-centers', {
      name: form.value.name.trim(),
      phone: form.value.phone || null,
      address: form.value.address || null,
      notes: form.value.notes || null,
      phones: form.value.phone ? [{ phone: form.value.phone.trim(), label: null }] : [],
    }, true);
    dialog.value = false;
    form.value = { name: '', phone: '', address: '', notes: '' };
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
    <PageHeader title="مراكز الصيانة" subtitle="المرجعيات — مراكز الخدمة وبيانات الاتصال">
      <template #actions>
        <v-btn v-if="auth.can('CostsManage')" color="primary" prepend-icon="mdi-plus" @click="dialog = true">مركز جديد</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <v-card>
      <v-card-text>
        <v-data-table
          :headers="[
            { title: 'الاسم', key: 'name', sortable: false },
            { title: 'الهاتف', key: 'phone', sortable: false },
            { title: 'العنوان', key: 'address', sortable: false },
            { title: 'ملاحظات', key: 'notes', sortable: false },
          ]"
          :items="items"
          :loading="loading"
          item-value="id"
          hover
        />
      </v-card-text>
    </v-card>

    <v-dialog v-model="dialog" max-width="480">
      <v-card>
        <v-card-title>مركز صيانة جديد</v-card-title>
        <v-card-text>
          <v-text-field v-model="form.name" label="الاسم *" :rules="[rules.required]" class="mb-2" />
          <v-text-field v-model="form.phone" label="الهاتف" class="mb-2" />
          <v-text-field v-model="form.address" label="العنوان" class="mb-2" />
          <v-textarea v-model="form.notes" label="ملاحظات" rows="2" />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="dialog = false">إلغاء</v-btn>
          <v-btn color="primary" :loading="saving" @click="save">حفظ</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
