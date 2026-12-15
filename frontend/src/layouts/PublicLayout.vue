<script setup lang="ts">
import { computed } from 'vue';
import { RouterView, RouterLink } from 'vue-router';
import { useTheme } from 'vuetify';
import { useAuthStore } from '../core/auth/store';

const auth = useAuthStore();
const theme = useTheme();
const dark = computed(() => theme.global.name.value === 'motorixDark');

function toggleTheme(): void {
  theme.global.name.value = dark.value ? 'motorixLight' : 'motorixDark';
}
</script>

<template>
  <v-app>
    <v-app-bar flat border density="comfortable" color="surface">
      <v-btn :to="{ name: 'market-home' }" variant="text" prepend-icon="mdi-motorbike" class="text-h6 font-weight-bold">
        Motorix <span class="gold-text ms-1">السوق</span>
      </v-btn>
      <v-spacer />
      <v-btn variant="text" :to="{ name: 'market-home' }" prepend-icon="mdi-car-multiple">السيارات</v-btn>
      <v-btn variant="text" :to="{ name: 'showrooms-directory' }" prepend-icon="mdi-store-outline">المعارض</v-btn>
      <v-btn icon variant="text" :title="dark ? 'الوضع الفاتح' : 'الوضع الداكن'" @click="toggleTheme">
        <v-icon :icon="dark ? 'mdi-white-balance-sunny' : 'mdi-moon-waning-crescent'" />
      </v-btn>
      <template v-if="auth.isAuthenticated">
        <v-btn variant="tonal" color="primary" prepend-icon="mdi-view-dashboard-outline" :to="{ name: 'dashboard' }">لوحة المعرض</v-btn>
      </template>
      <template v-else>
        <v-btn variant="tonal" color="primary" prepend-icon="mdi-login" :to="{ name: 'login' }">دخول المعارض</v-btn>
      </template>
    </v-app-bar>

    <v-main>
      <RouterView />
    </v-main>

    <v-footer app color="surface" class="text-caption text-medium-emphasis pa-4">
      <div class="w-100 text-center">Motorix — سوق السيارات ومدير المعارض</div>
    </v-footer>
  </v-app>
</template>
