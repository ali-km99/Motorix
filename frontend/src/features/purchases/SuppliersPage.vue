<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiGet, apiPatch, apiPost } from '../../core/api/client';
import type { CreateSupplierRequest, SupplierBalanceDto, SupplierDto } from '../../core/api/types';
import { useAuthStore } from '../../core/auth/store';
import { money } from '../../shared/utils/format';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';

const auth = useAuthStore();
const items = ref<SupplierDto[]>([]);
const loading = ref(false);
const error = ref<unknown>(null);
const dialog = ref(false);
const editing = ref<SupplierDto | null>(null);
const saving = ref(false);
const balance = ref<SupplierBalanceDto | null>(null);
const balanceDialog = ref(false);

const empty = { name: '', country: '', defaultCurrencyCode: '', contactPerson: '', phone: '', email: '', notes: '' };
const form = ref({ ...empty });

const rules = {
  required: (v: unknown) => !!v || 'هذا الحقل مطلوب',
};

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    items.value = await apiGet<SupplierDto[]>('/api/v1/finance/suppliers');
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

function openCreate(): void {
  editing.value = null;
  form.value = { ...empty };
  dialog.value = true;
}

function openEdit(supplier: SupplierDto): void {
  editing.value = supplier;
  form.value = {
    name: supplier.name,
    country: supplier.country ?? '',
    defaultCurrencyCode: supplier.defaultCurrencyCode ?? '',
    contactPerson: supplier.contactPerson ?? '',
    phone: supplier.phone ?? '',
    email: supplier.email ?? '',
    notes: supplier.notes ?? '',
  };
  dialog.value = true;
}

async function save(): Promise<void> {
  saving.value = true;
  error.value = null;
  try {
    const body: CreateSupplierRequest = {
      name: form.value.name.trim(),
      country: form.value.country || null,
      defaultCurrencyCode: form.value.defaultCurrencyCode || null,
      contactPerson: form.value.contactPerson || null,
      phone: form.value.phone || null,
      email: form.value.email || null,
      notes: form.value.notes || null,
    };
    if (editing.value) {
      await apiPatch(`/api/v1/finance/suppliers/${editing.value.id}`, body);
    } else {
      await apiPost('/api/v1/finance/suppliers', body, true);
    }
    dialog.value = false;
    await load();
  } catch (e) {
    error.value = e;
  } finally {
    saving.value = false;
  }
}

async function showBalance(supplier: SupplierDto): Promise<void> {
  error.value = null;
  try {
    balance.value = await apiGet<SupplierBalanceDto>(`/api/v1/finance/suppliers/${supplier.id}/balance`);
    balanceDialog.value = true;
  } catch (e) {
    error.value = e;
  }
}

onMounted(() => void load());
</script>

<template>
  <div>
    <PageHeader title="الموردون" subtitle="بيانات الموردين والالتزامات المتبقية">
      <template #actions>
        <v-btn v-if="auth.can('PurchasesManage')" color="primary" prepend-icon="mdi-plus" @click="openCreate">مورد جديد</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <v-card>
      <v-card-text>
        <v-data-table
          :headers="[
            { title: 'الاسم', key: 'name', sortable: false },
            { title: 'الدولة', key: 'country', sortable: false },
            { title: 'العملة', key: 'defaultCurrencyCode', sortable: false },
            { title: 'الهاتف', key: 'phone', sortable: false },
            { title: 'نشط', key: 'isActive', sortable: false },
            { title: '', key: 'actions', sortable: false, align: 'end' },
          ]"
          :items="items"
          :loading="loading"
          item-value="id"
          hover
        >
          <template #item.isActive="{ item }">
            <v-icon :icon="item.isActive ? 'mdi-check-circle' : 'mdi-close-circle'" :color="item.isActive ? 'success' : 'default'" />
          </template>
          <template #item.actions="{ item }">
            <v-btn size="small" variant="text" @click="showBalance(item)">الرصيد</v-btn>
            <v-btn v-if="auth.can('PurchasesManage')" size="small" variant="text" color="primary" @click="openEdit(item)">تعديل</v-btn>
          </template>
        </v-data-table>
      </v-card-text>
    </v-card>

    <v-dialog v-model="dialog" max-width="560">
      <v-card>
        <v-card-title>{{ editing ? 'تعديل مورد' : 'مورد جديد' }}</v-card-title>
        <v-card-text>
          <v-row dense>
            <v-col cols="12"><v-text-field v-model="form.name" label="الاسم *" :rules="[rules.required]" /></v-col>
            <v-col cols="6"><v-text-field v-model="form.country" label="الدولة" /></v-col>
            <v-col cols="6"><v-text-field v-model="form.defaultCurrencyCode" label="العملة الافتراضية" placeholder="USD" /></v-col>
            <v-col cols="6"><v-text-field v-model="form.contactPerson" label="الشخص المسؤول" /></v-col>
            <v-col cols="6"><v-text-field v-model="form.phone" label="الهاتف" /></v-col>
            <v-col cols="12"><v-text-field v-model="form.email" label="البريد الإلكتروني" /></v-col>
            <v-col cols="12"><v-textarea v-model="form.notes" label="ملاحظات" rows="2" /></v-col>
          </v-row>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="dialog = false">إلغاء</v-btn>
          <v-btn color="primary" :loading="saving" @click="save">حفظ</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <v-dialog v-model="balanceDialog" max-width="420">
      <v-card>
        <v-card-title>رصيد المورد</v-card-title>
        <v-card-text>
          <div class="text-h5 font-weight-bold">{{ money(balance?.outstandingFunctional) }}</div>
          <div class="text-caption text-medium-emphasis">المبلغ المستحق (وظيفي) — التزامات مطروحاً الإسندات</div>
        </v-card-text>
        <v-card-actions><v-spacer /><v-btn variant="text" @click="balanceDialog = false">إغلاق</v-btn></v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
