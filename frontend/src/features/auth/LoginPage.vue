<script setup lang="ts">
import { ref } from 'vue';
import { useRouter } from 'vue-router';
import { useAuthStore } from '../../core/auth/store';
import ErrorBanner from '../../shared/components/ErrorBanner.vue';

const auth = useAuthStore();
const router = useRouter();

const tenantSlug = ref('');
const username = ref('');
const password = ref('');
const error = ref<unknown>(null);
const valid = ref(false);

const rules = {
  required: (v: string) => !!v || 'هذا الحقل مطلوب',
};

async function submit(): Promise<void> {
  if (!valid.value) {
    return;
  }
  error.value = null;
  try {
    await auth.login(tenantSlug.value.trim(), username.value.trim(), password.value);
    await router.push({ name: 'dashboard' });
  } catch (e) {
    error.value = e;
  }
}
</script>

<template>
  <v-container class="fill-height" fluid>
    <v-row align="center" justify="center">
      <v-col cols="12" sm="8" md="5" lg="4">
        <v-card class="pa-4 pa-sm-6">
          <div class="text-center mb-6">
            <v-icon icon="mdi-motorbike" size="52" color="secondary" />
            <h1 class="text-h5 font-weight-bold mt-2">Motorix</h1>
            <div class="text-medium-emphasis text-body-2">تسجيل الدخول إلى لوحة إدارة المعرض</div>
          </div>

          <ErrorBanner :error="error" title="تعذر تسجيل الدخول" />

          <v-form v-model="valid" @submit.prevent="submit">
            <v-text-field
              v-model="tenantSlug"
              label="رابط المعرض (Tenant Slug)"
              prepend-inner-icon="mdi-store-outline"
              :rules="[rules.required]"
              class="mb-2"
            />
            <v-text-field
              v-model="username"
              label="اسم المستخدم"
              prepend-inner-icon="mdi-account-outline"
              :rules="[rules.required]"
              class="mb-2"
            />
            <v-text-field
              v-model="password"
              label="كلمة المرور"
              type="password"
              prepend-inner-icon="mdi-lock-outline"
              :rules="[rules.required]"
              class="mb-4"
            />
            <v-btn type="submit" color="primary" size="large" block :loading="auth.loading" prepend-icon="mdi-login">
              دخول
            </v-btn>
          </v-form>
        </v-card>
      </v-col>
    </v-row>
  </v-container>
</template>
