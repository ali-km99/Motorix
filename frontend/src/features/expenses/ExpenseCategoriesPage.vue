<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiGet, apiPost } from '../../core/api/client';
import type { ExpenseCategoryDto } from '../../core/api/types';
import { useAuthStore } from '../../core/auth/store';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';

const auth = useAuthStore();
const items = ref<ExpenseCategoryDto[]>([]);
const loading = ref(false);
const error = ref<unknown>(null);
const dialog = ref(false);
const saving = ref(false);
const name = ref('');

const rules = {
  required: (v: unknown) => !!v || 'هذا الحقل مطلوب',
};

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    items.value = await apiGet<ExpenseCategoryDto[]>('/api/v1/finance/expense-categories');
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
    await apiPost('/api/v1/finance/expense-categories', { name: name.value.trim() }, true);
    dialog.value = false;
    name.value = '';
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
    <PageHeader title="تصنيفات المصروفات" subtitle="التصنيفات المرجعية للمصروفات التشغيلية">
      <template #actions>
        <v-btn v-if="auth.can('ExpensesCreate')" color="primary" prepend-icon="mdi-plus" @click="dialog = true">تصنيف جديد</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <v-card>
      <v-card-text>
        <v-data-table :headers="[{ title: 'الاسم', key: 'name', sortable: false }]" :items="items" :loading="loading" item-value="id" hover />
      </v-card-text>
    </v-card>

    <v-dialog v-model="dialog" max-width="420">
      <v-card>
        <v-card-title>تصنيف جديد</v-card-title>
        <v-card-text>
          <v-text-field v-model="name" label="الاسم *" :rules="[rules.required]" />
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
