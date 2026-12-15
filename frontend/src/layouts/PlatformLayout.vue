<script setup lang="ts">
import { computed, ref } from 'vue';
import { useTheme } from 'vuetify';
import { useRouter, RouterView } from 'vue-router';
import { useAuthStore } from '../core/auth/store';

interface MenuItem {
  title: string;
  icon: string;
  to: string;
}

const auth = useAuthStore();
const router = useRouter();
const theme = useTheme();
const drawer = ref(true);
const dark = computed(() => theme.global.name.value === 'motorixDark');

function toggleTheme(): void {
  theme.global.name.value = dark.value ? 'motorixLight' : 'motorixDark';
}

const menu = ref<{ title: string; icon: string; items: MenuItem[] }[]>([
  {
    title: 'الرقابة',
    icon: 'mdi-shield-crown-outline',
    items: [
      { title: 'لوحة المؤشرات', icon: 'mdi-view-dashboard-outline', to: '/platform' },
      { title: 'المعارض', icon: 'mdi-store-outline', to: '/platform/showrooms' },
      { title: 'طلبات التوثيق', icon: 'mdi-shield-check-outline', to: '/platform/verifications' },
      { title: 'البلاغات', icon: 'mdi-alert-outline', to: '/platform/reports' },
    ],
  },
  {
    title: 'الفوترة',
    icon: 'mdi-cash-multiple',
    items: [
      { title: 'الخطط والميزات', icon: 'mdi-tag-multiple-outline', to: '/platform/plans' },
      { title: 'الاشتراكات', icon: 'mdi-account-multiple-outline', to: '/platform/subscriptions' },
      { title: 'الفواتير والدفعات', icon: 'mdi-receipt-text-outline', to: '/platform/invoices' },
    ],
  },
]);

async function logout(): Promise<void> {
  await auth.logout();
  await router.push({ name: 'login' });
}
</script>

<template>
  <v-navigation-drawer v-model="drawer" :permanent="$vuetify.display.mdAndUp" width="270">
    <div class="pa-4 d-flex align-center ga-3">
      <v-icon icon="mdi-shield-crown" size="34" color="secondary" />
      <div>
        <div class="text-h6 font-weight-bold">Motorix</div>
        <div class="text-caption text-medium-emphasis">لوحة المنصة</div>
      </div>
    </div>
    <v-divider />
    <v-list v-for="group in menu" :key="group.title" density="compact" nav class="py-1">
      <v-list-subheader class="text-uppercase text-caption text-medium-emphasis">{{ group.title }}</v-list-subheader>
      <v-list-item
        v-for="item in group.items"
        :key="item.to"
        :to="item.to"
        :prepend-icon="item.icon"
        :title="item.title"
        color="secondary"
        rounded="lg"
      />
    </v-list>
  </v-navigation-drawer>

  <v-app-bar flat border density="comfortable" color="surface">
    <v-app-bar-nav-icon @click="drawer = !drawer" />
    <v-toolbar-title class="text-body-1 font-weight-medium">
      إدارة المنصة — <span class="gold-text">Motorix</span>
    </v-toolbar-title>
    <v-spacer />
    <v-btn icon variant="text" :title="dark ? 'الوضع الفاتح' : 'الوضع الداكن'" @click="toggleTheme">
      <v-icon :icon="dark ? 'mdi-white-balance-sunny' : 'mdi-moon-waning-crescent'" />
    </v-btn>
    <v-menu>
      <template #activator="{ props }">
        <v-btn variant="text" v-bind="props" prepend-icon="mdi-account-circle-outline">
          {{ auth.me?.username }}
          <v-chip size="x-small" class="ms-2" color="secondary" variant="tonal">منصة</v-chip>
        </v-btn>
      </template>
      <v-list density="compact">
        <v-list-item prepend-icon="mdi-logout" title="تسجيل الخروج" @click="logout" />
      </v-list>
    </v-menu>
  </v-app-bar>

  <v-main>
    <v-container fluid class="pa-6">
      <RouterView />
    </v-container>
  </v-main>
</template>
