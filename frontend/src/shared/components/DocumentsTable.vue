<script setup lang="ts">
import { onMounted, watch } from 'vue';
import type { DocumentDto } from '../../core/api/types';
import { useDocuments } from '../composables/useDocuments';
import { money, formatDate } from '../utils/format';
import { docTypeLabel, docStatusLabel, DOC_STATUS, DOC_STATUS_COLOR } from '../utils/labels';
import StatusChip from './StatusChip.vue';
import ErrorBanner from './ErrorBanner.vue';

const props = withDefaults(
  defineProps<{
    docType?: number | null;
    party?: string | null;
    title?: string;
    showType?: boolean;
    hideFilters?: boolean;
  }>(),
  { docType: null, party: null, title: '', showType: false, hideFilters: false },
);

const emit = defineEmits<{ (event: 'select', doc: DocumentDto): void }>();

const docs = useDocuments({ docType: props.docType, party: props.party });

watch(
  () => props.docType,
  (value) => {
    docs.filter.docType = value;
    docs.filter.page = 1;
    void docs.load();
  },
);

function search(): void {
  docs.filter.page = 1;
  void docs.load();
}

function onPageChange(options: { page: number; itemsPerPage: number }): void {
  docs.filter.page = options.page;
  docs.filter.pageSize = options.itemsPerPage;
  void docs.load();
}

onMounted(() => void docs.load());

defineExpose({ reload: docs.load });
</script>

<template>
  <v-card>
    <v-card-title v-if="title || !$slots.actions" class="d-flex align-center flex-wrap ga-2 py-3">
      <span class="text-h6">{{ title }}</span>
      <v-spacer />
      <slot name="actions" />
    </v-card-title>

    <v-card-text v-if="!hideFilters" class="pb-0">
      <v-row dense>
        <v-col cols="12" md="3">
          <v-text-field
            v-model="docs.filter.search"
            label="بحث (رقم المستند/ملاحظات)"
            prepend-inner-icon="mdi-magnify"
            density="compact"
            clearable
            @keyup.enter="search"
            @click:clear="docs.filter.search = null; search()"
          />
        </v-col>
        <v-col cols="6" md="2">
          <v-select
            v-model="docs.filter.status"
            :items="Object.entries(DOC_STATUS).map(([value, label]) => ({ value: Number(value), title: label }))"
            label="الحالة"
            density="compact"
            clearable
            @update:model-value="search"
          />
        </v-col>
        <v-col cols="6" md="2">
          <v-text-field v-model="docs.filter.from" type="date" label="من تاريخ" density="compact" clearable @update:model-value="search" />
        </v-col>
        <v-col cols="6" md="2">
          <v-text-field v-model="docs.filter.to" type="date" label="إلى تاريخ" density="compact" clearable @update:model-value="search" />
        </v-col>
        <v-col cols="6" md="1" class="d-flex align-center">
          <v-btn variant="tonal" color="primary" prepend-icon="mdi-refresh" @click="search">تحديث</v-btn>
        </v-col>
      </v-row>
    </v-card-text>

    <v-card-text>
      <ErrorBanner :error="docs.error.value" />
      <v-data-table-server
        :headers="[
          { title: 'رقم المستند', key: 'docNumber', sortable: false },
          ...(showType ? [{ title: 'النوع', key: 'docType', sortable: false }] : []),
          { title: 'التاريخ', key: 'docDate', sortable: false },
          { title: 'الحالة', key: 'status', sortable: false },
          { title: 'المبلغ', key: 'originalAmount', sortable: false, align: 'start' },
          { title: 'المعادل الوظيفي', key: 'functionalAmount', sortable: false, align: 'start' },
          { title: '', key: 'actions', sortable: false, align: 'end' },
        ]"
        :items="docs.items.value"
        :items-length="docs.total.value"
        :loading="docs.loading.value"
        :items-per-page="docs.filter.pageSize"
        :page="docs.filter.page"
        item-value="id"
        hover
        @update:options="onPageChange"
      >
        <template #item.docNumber="{ item }">
          <span class="font-weight-medium">{{ (item as unknown as DocumentDto).docNumber }}</span>
        </template>
        <template #item.docType="{ item }">
          {{ docTypeLabel((item as unknown as DocumentDto).docType) }}
        </template>
        <template #item.docDate="{ item }">
          {{ formatDate((item as unknown as DocumentDto).docDate) }}
        </template>
        <template #item.status="{ item }">
          <StatusChip :status="(item as unknown as DocumentDto).status" />
        </template>
        <template #item.originalAmount="{ item }">
          {{ money((item as unknown as DocumentDto).originalAmount, (item as unknown as DocumentDto).currencyCode) }}
        </template>
        <template #item.functionalAmount="{ item }">
          {{ money((item as unknown as DocumentDto).functionalAmount) }}
        </template>
        <template #item.actions="{ item }">
          <v-btn size="small" variant="text" color="primary" prepend-icon="mdi-eye" @click="emit('select', item as unknown as DocumentDto)">
            عرض
          </v-btn>
        </template>
        <template #loading>
          <v-skeleton-loader type="table-row@6" />
        </template>
      </v-data-table-server>
    </v-card-text>
  </v-card>
</template>
