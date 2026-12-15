<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiGet, apiPost } from '../../core/api/client';
import type { InvoiceDto, PlatformPaymentDto, PlanDto } from '../../core/api/types';
import { formatDateTime, money } from '../../shared/utils/format';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';
import ConfirmDialog from '../../shared/components/ConfirmDialog.vue';

const invoices = ref<InvoiceDto[]>([]);
const plans = ref<PlanDto[]>([]);
const loading = ref(false);
const error = ref<unknown>(null);
const filter = ref<{ tenantId: number | null; status: number | null }>({ tenantId: null, status: null });

const STATUS_LABELS: Record<number, string> = {
  0: 'غير مدفوعة',
  1: 'مدفوعة',
  2: 'ملغاة',
  3: 'مستردة',
};

const STATUS_COLORS: Record<number, string> = {
  0: 'warning',
  1: 'success',
  2: 'default',
  3: 'info',
};

const PAYMENT_STATUS_LABELS: Record<number, string> = {
  0: 'معلق',
  1: 'ناجح',
  2: 'فاشل',
};

const PAYMENT_METHODS = [
  { value: 0, title: 'نقدًا' },
  { value: 1, title: 'تحويل بنكي' },
  { value: 2, title: 'سداد' },
  { value: 3, title: 'تداول' },
  { value: 4, title: 'تداول باي' },
  { value: 5, title: 'موبيمال' },
  { value: 6, title: 'إدفعلي' },
];

const createDialog = ref(false);
const createForm = ref({ tenantId: null as number | null, planId: '', amount: 0, currency: 'LYD', dueDate: '', notes: '' });

const detail = ref<InvoiceDto | null>(null);
const detailDialog = ref(false);
const payments = ref<PlatformPaymentDto[]>([]);
const paymentDialog = ref(false);
const paymentForm = ref({ method: 0, amount: 0, transactionReference: '', notes: '' });

const actionTarget = ref<InvoiceDto | null>(null);
const actionKind = ref<'cancel' | 'refund'>('cancel');
const saving = ref(false);

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    invoices.value = await apiGet<InvoiceDto[]>('/api/v1/platform/invoices', {
      tenantId: filter.value.tenantId ?? undefined,
      status: filter.value.status ?? undefined,
    });
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

async function create(): Promise<void> {
  saving.value = true;
  error.value = null;
  try {
    await apiPost('/api/v1/platform/invoices', {
      tenantId: createForm.value.tenantId,
      planId: createForm.value.planId,
      amount: createForm.value.amount,
      currency: createForm.value.currency,
      dueDate: new Date(createForm.value.dueDate).toISOString(),
      notes: createForm.value.notes || undefined,
    }, true);
    createDialog.value = false;
    await load();
  } catch (e) {
    error.value = e;
  } finally {
    saving.value = false;
  }
}

async function openDetail(invoice: InvoiceDto): Promise<void> {
  detail.value = invoice;
  error.value = null;
  try {
    payments.value = await apiGet<PlatformPaymentDto[]>(`/api/v1/platform/invoices/${invoice.id}/payments`);
    detailDialog.value = true;
  } catch (e) {
    error.value = e;
  }
}

async function recordPayment(): Promise<void> {
  if (!detail.value) {
    return;
  }
  saving.value = true;
  error.value = null;
  try {
    await apiPost(`/api/v1/platform/invoices/${detail.value.id}/payments`, {
      method: paymentForm.value.method,
      amount: paymentForm.value.amount,
      transactionReference: paymentForm.value.transactionReference || undefined,
      notes: paymentForm.value.notes || undefined,
    }, true);
    paymentDialog.value = false;
    paymentForm.value = { method: 0, amount: 0, transactionReference: '', notes: '' };
    payments.value = await apiGet<PlatformPaymentDto[]>(`/api/v1/platform/invoices/${detail.value.id}/payments`);
    await load();
  } catch (e) {
    error.value = e;
  } finally {
    saving.value = false;
  }
}

async function runAction(): Promise<void> {
  if (!actionTarget.value) {
    return;
  }
  saving.value = true;
  error.value = null;
  try {
    await apiPost(`/api/v1/platform/invoices/${actionTarget.value.id}/${actionKind.value}`, undefined, true);
    actionTarget.value = null;
    detailDialog.value = false;
    await load();
  } catch (e) {
    error.value = e;
  } finally {
    saving.value = false;
  }
}

onMounted(() => {
  void load();
  void apiGet<PlanDto[]>('/api/v1/platform/plans').then((p) => (plans.value = p)).catch(() => undefined);
});
</script>

<template>
  <div>
    <PageHeader title="الفواتير والدفعات" subtitle="فواتير اشتراكات المعارض — إنشاء ودفع وإلغاء واسترداد">
      <template #actions>
        <v-text-field
          v-model.number="filter.tenantId"
          label="المستأجر"
          type="number"
          density="compact"
          style="max-width: 110px"
          hide-details
          @keyup.enter="load"
        />
        <v-select
          v-model="filter.status"
          :items="[{ value: null, title: 'كل الحالات' }, ...Object.entries(STATUS_LABELS).map(([value, title]) => ({ value: Number(value), title }))]"
          label="الحالة"
          density="compact"
          style="max-width: 150px"
          hide-details
          @update:model-value="load"
        />
        <v-btn variant="tonal" color="primary" prepend-icon="mdi-refresh" @click="load">تحديث</v-btn>
        <v-btn color="primary" prepend-icon="mdi-plus" @click="createDialog = true">فاتورة</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <v-card>
      <v-card-text>
        <v-data-table
          :headers="[
            { title: 'الفاتورة', key: 'invoiceNumber', sortable: false },
            { title: 'المستأجر', key: 'tenantId', sortable: false },
            { title: 'المبلغ', key: 'amount', sortable: false },
            { title: 'الحالة', key: 'status', sortable: false },
            { title: 'الاستحقاق', key: 'dueDate', sortable: false },
            { title: 'دُفعت', key: 'paidAt', sortable: false },
            { title: '', key: 'actions', sortable: false, align: 'end' },
          ]"
          :items="invoices"
          :loading="loading"
          item-value="id"
          hover
        >
          <template #item.invoiceNumber="{ item }">
            <span class="font-weight-medium">{{ item.invoiceNumber }}</span>
            <div v-if="item.notes" class="text-caption text-medium-emphasis text-truncate" style="max-width: 160px">{{ item.notes }}</div>
          </template>
          <template #item.tenantId="{ item }">#{{ item.tenantId }}</template>
          <template #item.amount="{ item }">{{ money(item.amount) }} {{ item.currency }}</template>
          <template #item.status="{ item }">
            <v-chip size="small" :color="STATUS_COLORS[item.status] ?? 'default'" variant="tonal">
              {{ STATUS_LABELS[item.status] ?? item.status }}
            </v-chip>
          </template>
          <template #item.dueDate="{ item }">{{ formatDateTime(item.dueDate) }}</template>
          <template #item.paidAt="{ item }">{{ item.paidAt ? formatDateTime(item.paidAt) : '—' }}</template>
          <template #item.actions="{ item }">
            <v-btn size="small" variant="text" @click="openDetail(item)">الدفعات</v-btn>
            <v-btn v-if="item.status === 0" size="small" variant="text" color="error" @click="actionTarget = item; actionKind = 'cancel'">إلغاء</v-btn>
            <v-btn v-if="item.status === 1" size="small" variant="text" color="info" @click="actionTarget = item; actionKind = 'refund'">استرداد</v-btn>
          </template>
        </v-data-table>
      </v-card-text>
    </v-card>

    <!-- فاتورة جديدة -->
    <v-dialog v-model="createDialog" max-width="520">
      <v-card>
        <v-card-title>فاتورة جديدة</v-card-title>
        <v-card-text>
          <v-row dense>
            <v-col cols="6"><v-text-field v-model.number="createForm.tenantId" label="المستأجر *" type="number" /></v-col>
            <v-col cols="6">
              <v-select
                v-model="createForm.planId"
                :items="plans.filter((p) => p.isActive).map((p) => ({ value: p.id, title: `${p.name} (${p.code})` }))"
                label="الخطة *"
              />
            </v-col>
            <v-col cols="6"><v-text-field v-model.number="createForm.amount" label="المبلغ *" type="number" /></v-col>
            <v-col cols="6"><v-text-field v-model="createForm.currency" label="العملة *" /></v-col>
            <v-col cols="12"><v-text-field v-model="createForm.dueDate" label="الاستحقاق *" type="date" /></v-col>
            <v-col cols="12"><v-textarea v-model="createForm.notes" label="ملاحظات" rows="2" /></v-col>
          </v-row>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="createDialog = false">إلغاء</v-btn>
          <v-btn color="primary" :loading="saving" @click="create">إنشاء</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- الدفعات -->
    <v-dialog v-model="detailDialog" max-width="560">
      <v-card v-if="detail">
        <v-card-title>دفعتا الفاتورة {{ detail.invoiceNumber }}</v-card-title>
        <v-card-text>
          <div class="d-flex align-center mb-3">
            <div>{{ money(detail.amount) }} {{ detail.currency }}</div>
            <v-chip size="small" :color="STATUS_COLORS[detail.status] ?? 'default'" variant="tonal" class="ms-2">
              {{ STATUS_LABELS[detail.status] ?? detail.status }}
            </v-chip>
            <v-spacer />
            <v-btn v-if="detail.status === 0" size="small" color="primary" variant="tonal" prepend-icon="mdi-plus" @click="paymentDialog = true">تسجيل دفعة</v-btn>
          </div>
          <v-table density="compact">
            <thead>
              <tr><th>الطريقة</th><th>المبلغ</th><th>الحالة</th><th>المرجع</th><th>سُجلت</th></tr>
            </thead>
            <tbody>
              <tr v-for="payment in payments" :key="payment.id">
                <td>{{ PAYMENT_METHODS[payment.method]?.title ?? payment.method }}</td>
                <td>{{ money(payment.amount) }}</td>
                <td>{{ PAYMENT_STATUS_LABELS[payment.status] ?? payment.status }}</td>
                <td>{{ payment.transactionReference ?? '—' }}</td>
                <td>{{ formatDateTime(payment.createdAt) }}</td>
              </tr>
              <tr v-if="!payments.length">
                <td colspan="5" class="text-medium-emphasis">لا دفعات مسجلة</td>
              </tr>
            </tbody>
          </v-table>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="detailDialog = false">إغلاق</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- تسجيل دفعة -->
    <v-dialog v-model="paymentDialog" max-width="480">
      <v-card>
        <v-card-title>تسجيل دفعة — {{ detail?.invoiceNumber }}</v-card-title>
        <v-card-text>
          <v-select v-model="paymentForm.method" :items="PAYMENT_METHODS" label="الطريقة (0–7)" class="mb-2" />
          <v-text-field v-model.number="paymentForm.amount" label="المبلغ *" type="number" class="mb-2" />
          <v-text-field v-model="paymentForm.transactionReference" label="مرجع العملية" class="mb-2" />
          <v-textarea v-model="paymentForm.notes" label="ملاحظات" rows="2" />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="paymentDialog = false">إلغاء</v-btn>
          <v-btn color="primary" :loading="saving" @click="recordPayment">حفظ</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- إلغاء/استرداد -->
    <ConfirmDialog
      :model-value="actionTarget !== null"
      :title="actionKind === 'cancel' ? 'إلغاء الفاتورة' : 'استرداد الفاتورة'"
      :message="`${actionKind === 'cancel' ? 'تأكيد إلغاء' : 'تأكيد استرداد'} الفاتورة ${actionTarget?.invoiceNumber}؟`"
      :confirm-text="actionKind === 'cancel' ? 'إلغاء الفاتورة' : 'استرداد'"
      confirm-color="error"
      :loading="saving"
      @confirm="runAction"
      @update:model-value="(v: boolean) => { if (!v) actionTarget = null; }"
    />
  </div>
</template>
