<script setup lang="ts">
import { computed, onMounted, ref } from 'vue';
import { useRoute } from 'vue-router';
import { apiGet, apiPost } from '../../core/api/client';
import type {
  AccountItem,
  BalanceDto,
  CashboxDto,
  CashboxEntryDto,
  CashEntryRequest,
  LotDto,
  OpeningBalanceRequest,
  TransferRequest,
} from '../../core/api/types';
import { useAuthStore } from '../../core/auth/store';
import { money, formatDateTime, todayIso } from '../../shared/utils/format';
import { CASHBOX_TYPES, ENTRY_DIRECTIONS } from '../../shared/utils/labels';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';

const route = useRoute();
const auth = useAuthStore();
const cashboxId = computed(() => Number(route.params.id));

const box = ref<CashboxDto | null>(null);
const balance = ref<BalanceDto | null>(null);
const entries = ref<CashboxEntryDto[]>([]);
const lots = ref<LotDto[]>([]);
const accounts = ref<AccountItem[]>([]);
const loading = ref(false);
const error = ref<unknown>(null);
const from = ref<string | null>(null);
const to = ref<string | null>(null);

type DialogKind = 'entry' | 'opening' | 'transfer' | null;
const activeDialog = ref<DialogKind>(null);
const saving = ref(false);

const entryForm = ref<CashEntryRequest>({ direction: 0, amount: 0, rate: 1, counterAccountId: 0, occurredAt: null, notes: '' });
const openingForm = ref<OpeningBalanceRequest>({ cashboxId: 0, amount: 0, rate: 1, occurredAt: null, notes: '' });
const transferForm = ref<TransferRequest>({ fromCashboxId: 0, toCashboxId: 0, amount: 0, occurredAt: todayIso(), notes: '' });
const cashboxes = ref<CashboxDto[]>([]);

const rules = {
  required: (v: unknown) => !!v || 'هذا الحقل مطلوب',
  positive: (v: number) => v > 0 || 'المبلغ يجب أن يكون أكبر من صفر',
};

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    const [list, balanceResult, entriesResult, lotsResult, accountsResult] = await Promise.all([
      apiGet<CashboxDto[]>('/api/v1/finance/cashboxes'),
      apiGet<BalanceDto>(`/api/v1/finance/cashboxes/${cashboxId.value}/balance`),
      apiGet<CashboxEntryDto[]>(`/api/v1/finance/cashboxes/${cashboxId.value}/entries`, {
        from: from.value ?? undefined,
        to: to.value ?? undefined,
      }),
      apiGet<LotDto[]>(`/api/v1/finance/cashboxes/${cashboxId.value}/lots`),
      apiGet<AccountItem[]>('/api/v1/finance/accounts'),
    ]);
    cashboxes.value = list;
    box.value = list.find((b) => b.id === cashboxId.value) ?? null;
    balance.value = balanceResult;
    entries.value = entriesResult;
    lots.value = lotsResult;
    accounts.value = accountsResult;
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

function openEntry(direction: number): void {
  entryForm.value = { direction, amount: 0, rate: 1, counterAccountId: accounts.value[0]?.id ?? 0, occurredAt: todayIso(), notes: '' };
  activeDialog.value = 'entry';
}

function openOpening(): void {
  openingForm.value = { cashboxId: cashboxId.value, amount: 0, rate: 1, occurredAt: todayIso(), notes: '' };
  activeDialog.value = 'opening';
}

function openTransfer(): void {
  transferForm.value = { fromCashboxId: cashboxId.value, toCashboxId: 0, amount: 0, occurredAt: todayIso(), notes: '' };
  activeDialog.value = 'transfer';
}

async function save(): Promise<void> {
  saving.value = true;
  error.value = null;
  try {
    if (activeDialog.value === 'entry') {
      await apiPost(`/api/v1/finance/cashboxes/${cashboxId.value}/entries`, entryForm.value, true);
    } else if (activeDialog.value === 'opening') {
      await apiPost(`/api/v1/finance/cashboxes/${cashboxId.value}/opening-balance`, openingForm.value, true);
    } else if (activeDialog.value === 'transfer') {
      await apiPost('/api/v1/finance/transfers', transferForm.value, true);
    }
    activeDialog.value = null;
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
    <PageHeader
      :title="box ? `خزينة: ${box.name}` : 'تفاصيل الخزينة'"
      :subtitle="box ? `${CASHBOX_TYPES[box.type] ?? ''} · ${box.currencyCode} · MWA: ${box.mwaBookRate}` : ''"
    >
      <template #actions>
        <v-btn variant="text" prepend-icon="mdi-arrow-right" :to="{ name: 'treasury' }">رجوع</v-btn>
        <v-btn v-if="auth.can('TreasuryManage')" color="success" prepend-icon="mdi-cash-plus" @click="openEntry(0)">قبض</v-btn>
        <v-btn v-if="auth.can('TreasuryManage')" color="warning" prepend-icon="mdi-cash-minus" @click="openEntry(1)">صرف</v-btn>
        <v-btn v-if="auth.can('TreasuryManage')" variant="tonal" prepend-icon="mdi-bank-transfer" @click="openTransfer">تحويل</v-btn>
        <v-btn v-if="auth.can('TreasuryManage')" variant="tonal" prepend-icon="mdi-lock-open-outline" @click="openOpening">رصيد افتتاحي</v-btn>
      </template>
    </PageHeader>

    <ErrorBanner :error="error" />

    <v-row class="mb-2">
      <v-col cols="12" md="4">
        <v-card>
          <v-card-text>
            <div class="text-medium-emphasis text-body-2">الرصيد الحالي (مشتق)</div>
            <div class="text-h5 font-weight-bold">{{ money(balance?.balance, box?.currencyCode) }}</div>
            <div class="text-caption text-medium-emphasis">الرصيد المخزّن مؤقتاً: {{ money(balance?.cachedBalance, box?.currencyCode) }}</div>
          </v-card-text>
        </v-card>
      </v-col>
    </v-row>

    <v-card class="mb-4">
      <v-card-title class="d-flex align-center flex-wrap ga-2 py-3">
        <span class="text-h6">كشف الحركات</span>
        <v-spacer />
        <v-text-field v-model="from" type="date" label="من" density="compact" style="max-width: 150px" hide-details clearable @update:model-value="load" />
        <v-text-field v-model="to" type="date" label="إلى" density="compact" style="max-width: 150px" hide-details clearable @update:model-value="load" />
        <v-btn variant="tonal" color="primary" prepend-icon="mdi-refresh" @click="load">تحديث</v-btn>
      </v-card-title>
      <v-card-text>
        <v-data-table
          :headers="[
            { title: 'الترتيب', key: 'sequenceNo', sortable: false },
            { title: 'الاتجاه', key: 'direction', sortable: false },
            { title: 'المبلغ', key: 'amount', sortable: false },
            { title: 'التاريخ', key: 'occurredAt', sortable: false },
            { title: 'المستند', key: 'documentId', sortable: false },
            { title: 'ملاحظات', key: 'notes', sortable: false },
          ]"
          :items="entries"
          item-value="id"
          density="compact"
          hover
        >
          <template #item.direction="{ item }">
            <v-chip size="x-small" :color="item.direction === 0 ? 'success' : 'warning'" variant="tonal">
              {{ ENTRY_DIRECTIONS[item.direction] ?? item.direction }}
            </v-chip>
          </template>
          <template #item.amount="{ item }">{{ money(item.amount, box?.currencyCode) }}</template>
          <template #item.occurredAt="{ item }">{{ formatDateTime(item.occurredAt) }}</template>
        </v-data-table>
      </v-card-text>
    </v-card>

    <v-card>
      <v-card-title class="text-h6 py-3">اللوتات (سجل الواردات و MWA)</v-card-title>
      <v-card-text>
        <v-data-table
          :headers="[
            { title: 'التاريخ', key: 'lotDate', sortable: false },
            { title: 'الوحدات', key: 'unitsReceived', sortable: false },
            { title: 'سعر الصرف الفعلي', key: 'effectiveRate', sortable: false },
            { title: 'التكلفة الدفترية', key: 'bookCostFunctional', sortable: false },
            { title: 'معكوس المصدر', key: 'sourceReversed', sortable: false },
          ]"
          :items="lots"
          item-value="id"
          density="compact"
        >
          <template #item.lotDate="{ item }">{{ formatDateTime(item.lotDate) }}</template>
          <template #item.unitsReceived="{ item }">{{ money(item.unitsReceived) }}</template>
          <template #item.effectiveRate="{ item }">{{ money(item.effectiveRate) }}</template>
          <template #item.bookCostFunctional="{ item }">{{ money(item.bookCostFunctional) }}</template>
          <template #item.sourceReversed="{ item }">
            <v-icon v-if="item.sourceReversed" icon="mdi-alert" color="warning" />
          </template>
        </v-data-table>
      </v-card-text>
    </v-card>

    <!-- حركة قبض/صرف -->
    <v-dialog :model-value="activeDialog === 'entry'" max-width="520" @update:model-value="activeDialog = null">
      <v-card>
        <v-card-title>{{ entryForm.direction === 0 ? 'قبض إلى الخزينة' : 'صرف من الخزينة' }}</v-card-title>
        <v-card-text>
          <v-text-field v-model.number="entryForm.amount" type="number" label="المبلغ *" :rules="[rules.required, rules.positive]" class="mb-2" />
          <v-text-field v-model.number="entryForm.rate" type="number" label="سعر الصرف" class="mb-2" />
          <v-select
            v-model="entryForm.counterAccountId"
            :items="accounts.map((a) => ({ value: a.id, title: `${a.code} — ${a.name}` }))"
            label="الحساب المقابل *"
            :rules="[rules.required]"
            class="mb-2"
          />
          <v-text-field v-model="entryForm.occurredAt" type="date" label="التاريخ" class="mb-2" />
          <v-textarea v-model="entryForm.notes" label="ملاحظات" rows="2" />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="activeDialog = null">إلغاء</v-btn>
          <v-btn color="primary" :loading="saving" @click="save">حفظ</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- رصيد افتتاحي -->
    <v-dialog :model-value="activeDialog === 'opening'" max-width="520" @update:model-value="activeDialog = null">
      <v-card>
        <v-card-title>رصيد افتتاحي</v-card-title>
        <v-card-text>
          <v-text-field v-model.number="openingForm.amount" type="number" label="المبلغ *" :rules="[rules.required, rules.positive]" class="mb-2" />
          <v-text-field v-model.number="openingForm.rate" type="number" label="سعر الصرف *" :rules="[rules.required]" class="mb-2" />
          <v-text-field v-model="openingForm.occurredAt" type="date" label="التاريخ" class="mb-2" />
          <v-textarea v-model="openingForm.notes" label="ملاحظات" rows="2" />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="activeDialog = null">إلغاء</v-btn>
          <v-btn color="primary" :loading="saving" @click="save">حفظ</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>

    <!-- تحويل -->
    <v-dialog :model-value="activeDialog === 'transfer'" max-width="520" @update:model-value="activeDialog = null">
      <v-card>
        <v-card-title>تحويل بين خزائنتين (نفس العملة فقط)</v-card-title>
        <v-card-text>
          <v-select
            v-model="transferForm.toCashboxId"
            :items="cashboxes.filter((b) => b.id !== cashboxId).map((b) => ({ value: b.id, title: `${b.name} (${b.currencyCode})` }))"
            label="الخزينة المستلمة *"
            :rules="[rules.required]"
            class="mb-2"
          />
          <v-text-field v-model.number="transferForm.amount" type="number" label="المبلغ *" :rules="[rules.required, rules.positive]" class="mb-2" />
          <v-text-field v-model="transferForm.occurredAt" type="date" label="التاريخ" class="mb-2" />
          <v-textarea v-model="transferForm.notes" label="ملاحظات" rows="2" />
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="activeDialog = null">إلغاء</v-btn>
          <v-btn color="primary" :loading="saving" @click="save">تحويل</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
