<script setup lang="ts">
import { onMounted, ref } from 'vue';
import { apiGet, apiPost } from '../../core/api/client';
import type { SubmitVerificationRequest, VerificationDocumentSpec, VerificationRequestDto } from '../../core/api/types';
import { useAuthStore } from '../../core/auth/store';
import { formatDateTime } from '../../shared/utils/format';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';
import PageHeader from '../../shared/components/PageHeader.vue';

const auth = useAuthStore();
const request = ref<VerificationRequestDto | null>(null);
const loading = ref(false);
const error = ref<unknown>(null);
const saving = ref(false);

const form = ref<{ notes: string; documents: VerificationDocumentSpec[] }>({
  notes: '',
  documents: [{ documentType: 'commercial-register', fileUrl: '' }],
});

const STATUS_LABELS: Record<number, string> = {
  0: 'قيد المراجعة',
  1: 'مقبول',
  2: 'مرفوض',
};

const STATUS_COLORS: Record<number, string> = {
  0: 'warning',
  1: 'success',
  2: 'error',
};

async function load(): Promise<void> {
  loading.value = true;
  error.value = null;
  try {
    const result = await apiGet<VerificationRequestDto | null>('/api/v1/tenants/verification');
    request.value = result;
  } catch (e) {
    error.value = e;
  } finally {
    loading.value = false;
  }
}

function addDocument(): void {
  form.value.documents.push({ documentType: '', fileUrl: '' });
}

async function submit(): Promise<void> {
  saving.value = true;
  error.value = null;
  try {
    const payload: SubmitVerificationRequest = {
      notes: form.value.notes || null,
      documents: form.value.documents.filter((d) => d.documentType.trim() && d.fileUrl.trim()),
    };
    await apiPost('/api/v1/tenants/verification', payload, true);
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
      title="توثيق المعرض"
      subtitle="طلب التوثيق (الشارة الذهبية) — للمالك فقط؛ تُراجعه إدارة المنصة"
    />

    <ErrorBanner :error="error" />

    <!-- الطلب الحالي -->
    <v-card v-if="request" class="mb-4">
      <v-card-text>
        <div class="d-flex align-center ga-3 mb-3">
          <v-chip :color="STATUS_COLORS[request.status] ?? 'default'" variant="tonal">
            {{ STATUS_LABELS[request.status] ?? request.status }}
          </v-chip>
          <span class="text-medium-emphasis text-body-2">أُرسل {{ formatDateTime(request.submittedAt) }}</span>
          <span v-if="request.reviewedAt" class="text-medium-emphasis text-body-2">· رُوجع {{ formatDateTime(request.reviewedAt) }}</span>
        </div>
        <div v-if="request.notes" class="mb-2"><strong>ملاحظاتك:</strong> {{ request.notes }}</div>
        <div v-if="request.rejectionReason" class="mb-2 text-error"><strong>سبب الرفض:</strong> {{ request.rejectionReason }}</div>
        <v-table v-if="request.documents.length" density="compact">
          <thead>
            <tr><th>نوع المستند</th><th>الرابط</th></tr>
          </thead>
          <tbody>
            <tr v-for="doc in request.documents" :key="doc.id">
              <td>{{ doc.documentType }}</td>
              <td><a :href="doc.fileUrl" target="_blank" class="text-decoration-none">{{ doc.fileUrl }}</a></td>
            </tr>
          </tbody>
        </v-table>
      </v-card-text>
    </v-card>

    <!-- نموذج جديد (المالك فقط + لا طلب قيد المراجعة) -->
    <v-card v-if="auth.me?.role === 'Owner' && (!request || request.status === 2)">
      <v-card-title class="text-subtitle-1">{{ request ? 'إرسال طلب جديد بعد الرفض' : 'إرسال طلب توثيق' }}</v-card-title>
      <v-card-text>
        <v-textarea v-model="form.notes" label="ملاحظات (اختياري)" rows="2" class="mb-2" />
        <div class="text-subtitle-2 mb-2">المستندات المؤيدة (روابط الملفات)</div>
        <v-row v-for="(doc, index) in form.documents" :key="index" dense class="align-center mb-1">
          <v-col cols="4"><v-text-field v-model="doc.documentType" label="نوع المستند" hide-details placeholder="commercial-register" /></v-col>
          <v-col cols="7"><v-text-field v-model="doc.fileUrl" label="رابط الملف" hide-details /></v-col>
          <v-col cols="1">
            <v-btn icon="mdi-delete" variant="text" color="error" size="small" :disabled="form.documents.length === 1" @click="form.documents.splice(index, 1)" />
          </v-col>
        </v-row>
        <v-btn size="small" variant="tonal" class="mt-2 mb-4" prepend-icon="mdi-plus" @click="addDocument">مستند آخر</v-btn>
        <div>
          <v-btn color="primary" :loading="saving" prepend-icon="mdi-shield-check" @click="submit">إرسال الطلب</v-btn>
        </div>
      </v-card-text>
    </v-card>

    <v-alert v-else-if="request && request.status === 0" type="info" variant="tonal" class="mt-4">
      طلبك قيد المراجعة — يمكنك إرسال طلب جديد بعد المراجعة.
    </v-alert>
    <v-alert v-else-if="request && request.status === 1" type="success" variant="tonal" class="mt-4">
      معرضك موثّق — تظهر الشارة الذهبية في السوق.
    </v-alert>
  </div>
</template>
