<script setup lang="ts">
import { ref } from 'vue';
import type { DocumentDto } from '../../core/api/types';
import { apiGet } from '../../core/api/client';
import { money, formatDate, formatDateTime } from '../../shared/utils/format';
import { docTypeLabel, docStatusLabel } from '../../shared/utils/labels';
import PageHeader from '../../shared/components/PageHeader.vue';
import DocumentsTable from '../../shared/components/DocumentsTable.vue';
import StatusChip from '../../shared/components/StatusChip.vue';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';

const table = ref<InstanceType<typeof DocumentsTable> | null>(null);
const detail = ref<(DocumentDto & { dueDate?: string | null }) | null>(null);
const effects = ref<{ entries: unknown[]; journal: unknown[] } | null>(null);
const detailDialog = ref(false);
const error = ref<unknown>(null);

async function showDetail(doc: DocumentDto): Promise<void> {
  error.value = null;
  try {
    detail.value = await apiGet(`/api/v1/finance/documents/${doc.id}`);
    effects.value = await apiGet(`/api/v1/finance/documents/${doc.id}/effects`);
    detailDialog.value = true;
  } catch (e) {
    error.value = e;
  }
}
</script>

<template>
  <div>
    <PageHeader title="دفتر المستندات" subtitle="كل المستندات المالية — فلاتر النوع/الحالة/التاريخ + الأثر المحاسبي لكل مستند" />

    <ErrorBanner :error="error" />

    <DocumentsTable ref="table" :doc-type="null" show-type title="المستندات" @select="showDetail" />

    <v-dialog v-model="detailDialog" max-width="640">
      <v-card v-if="detail">
        <v-card-title class="d-flex align-center">
          {{ detail.docNumber }}
          <v-spacer />
          <StatusChip :status="detail.status" />
        </v-card-title>
        <v-card-text>
          <v-table density="compact">
            <tbody>
              <tr><td>النوع</td><td class="text-start">{{ docTypeLabel(detail.docType) }}</td></tr>
              <tr><td>التاريخ</td><td class="text-start">{{ formatDate(detail.docDate) }}</td></tr>
              <tr><td>الحالة</td><td class="text-start">{{ docStatusLabel(detail.status) }}</td></tr>
              <tr><td>المبلغ</td><td class="text-start">{{ money(detail.originalAmount, detail.currencyCode) }}</td></tr>
              <tr><td>سعر الاعتراف</td><td class="text-start">{{ detail.recognitionRate }}</td></tr>
              <tr><td>المعادل الوظيفي</td><td class="text-start">{{ money(detail.functionalAmount) }}</td></tr>
              <tr v-if="detail.reversalOfId"><td>عكس لـ</td><td class="text-start">#{{ detail.reversalOfId }}</td></tr>
              <tr v-if="detail.replacedById"><td>استُبدل بـ</td><td class="text-start">#{{ detail.replacedById }}</td></tr>
              <tr v-if="detail.correctionReason"><td>سبب التصحيح</td><td class="text-start">{{ detail.correctionReason }}</td></tr>
            </tbody>
          </v-table>

          <div class="text-subtitle-2 mt-3 mb-1">الأثر (حركات الخزائن والقيود)</div>
          <div class="text-caption text-medium-emphasis">
            حركات خزائن: {{ effects?.entries.length ?? 0 }} · قيود يومية: {{ effects?.journal.length ?? 0 }}
          </div>
        </v-card-text>
        <v-card-actions>
          <v-spacer />
          <v-btn variant="text" @click="detailDialog = false">إغلاق</v-btn>
        </v-card-actions>
      </v-card>
    </v-dialog>
  </div>
</template>
