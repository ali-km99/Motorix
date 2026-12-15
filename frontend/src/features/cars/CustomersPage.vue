<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiDelete, apiGet, apiPost, apiPut } from '../../core/api/client';
import type { CustomerDto, PagedResult } from '../../core/api/types';
import { useAuthStore } from '../../core/auth/store';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';
import ConfirmDialog from '../../shared/components/ConfirmDialog.vue';

const auth = useAuthStore();
const items = ref<CustomerDto[]>([]);
const total = ref(0);
const loading = ref(false);
const error = ref<unknown>(null);
const search = ref<string | null>(null);
const page = ref(1);
const pageSize = ref(20);

const dialog = ref(false);
const editing = ref<CustomerDto | null>(null);
const form = ref({ name: '', phone: '', notes: '' });
const saving = ref(false);
const deleteTarget = ref<CustomerDto | null>(null);

const rules = {
  required: (v: unknown) => !!v || 'هذا الحقل مطلوب',
};

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    const result = await apiGet<PagedResult<CustomerDto>>('/api/v1/customers', {
      page: page.value,
      pageSize: pageSize.value,
      search: search.value ?? undefined,
    });
    items.value = result.items;
    total.value = result.totalCount;
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

function openCreate(): void {
  editing.value = null;
  form.value = { name: '', phone: '', notes: '' };
  dialog.value = true;
}

function openEdit(customer: CustomerDto): void {
  editing.value = customer;
  form.value = { name: customer.name, phone: customer.phone, notes: customer.notes ?? '' };
  dialog.value = true;
}

async function save(): Promise<void> {
  saving.value = true;
  error.value = null;
  try {
    const body = { name: form.value.name.trim(), phone: form.value.phone.trim(), notes: form.value.notes || null };
    if (editing.value) {
      await apiPut(`/api/v1/customers/${editing.value.id}`, { ...body, name: body.name || null, phone: body.phone || null });
    } else {
      await apiPost('/api/v1/customers', body);
    }
    dialog.value = false;
    await load();
  } catch (e) {
    error.value = e;
  } finally {
    saving.value = false;
  }
}

async function remove(): Promise<void> {
  if (!deleteTarget.value) {
    return;
  }
  try {
    await apiDelete(`/api/v1/customers/${deleteTarget.value.id}`);
    deleteTarget.value = null;
    await load();
  } catch (e) {
    error.value = e;
  }
}

function onOptions(options: { page: number; itemsPerPage: number }): void {
  page.value = options.page;
  pageSize.value = options.itemsPerPage;
  void load();
}

onMounted(() => void load());
</script>

<template>
  <div>
    <PageHeader title="العملاء" subtitle="عملاء المبيعات والتحصيل">
      <template #actions>
        <v-btn v-if="auth.can('CustomersCreate')" color="primary" prepend-icon="mdi-plus" @click="openCreate">عميل جديد</v-btn>
      </template>
    </PageHeader>

    <v-card>
      <v-card-text class="pb-0">
        <v-row dense>
          <v-col cols="12" md="4">
            <v-text-field v-model="search" label="بحث بالاسم/الهاتف" prepend-inner-icon="mdi-magnify" density="compact" clearable @keyup.enter="load" />
          </v-col>
          <v-col cols="6" md="2" class="d-flex align-center">
            <v-btn variant="tonal" color="primary" prepend-icon="mdi-refresh" @click="load">تحديث</v-btn>
          </v-col>
        </v-row>
      </v-card-text>
      <v-card-text>
        <ErrorBanner :error="error" />
        <v-data-table-server
          :headers="[
            { title: 'الاسم', key: 'name', sortable: false },
            { title: 'الهاتف', key: 'phone', sortable: false },
            { title: 'ملاحظات', key: 'notes', sortable: false },
            { title: '', key: 'actions', sortable: false, align: 'end' },
          ]"
          :items="items"
          :items-length="total"
          :loading="loading"
          :items-per-page="pageSize"
          :page="page"
          item-value="id"
          hover
          @update:options="onOptions"
        >
          <template #item.actions="{ item }">
            <v-btn v-if="auth.can('CustomersEdit')" size="small" variant="text" color="primary" @click="openEdit(item)">تعديل</v-btn>
            <v-btn v-if="auth.can('CustomersDelete')" size="small" variant="text" color="error" @click="deleteTarget = item">حذف</v-btn>
          </template>
        </v-data-table-server>
      </v-card-text>
    </v-card>

    <v-dialog v-model="dialog" max-width="480">
      <v-card>
        <v-card-title>{{ editing ? 'تعديل عميل' : 'عميل جديد' }}</v-card-title>
        <v-card-text>
          <v-text-field v-model="form.name" label="الاسم *" :rules="[rules.required]" class="mb-2" />
          <v-text-field v-model="form.phone" label="الهاتف *" :rules="[rules.required]" class="mb-2" />
          <v-textarea v-model="form.notes" label="ملاحظات" rows="2" />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="dialog = false">إلغاء</v-btn>
          <v-btn color="primary" :loading="saving" @click="save">حفظ</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <ConfirmDialog
      :model-value="deleteTarget !== null"
      title="حذف عميل"
      :message="`تأكيد حذف «${deleteTarget?.name}»؟`"
      confirm-text="حذف"
      confirm-color="error"
      @confirm="remove"
      @update:model-value="(v: boolean) => { if (!v) deleteTarget = null; }"
    />
  </div>
</template>
