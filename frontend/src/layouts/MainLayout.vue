<script setup lang="ts">
import { computed, ref } from 'vue';
import { useTheme } from 'vuetify';
import { useRouter, RouterView } from 'vue-router';
import { useAuthStore } from '../core/auth/store';

interface MenuItem {
  title: string;
  icon: string;
  to: string;
  permission?: string;
}

interface MenuGroup {
  title: string;
  icon: string;
  items: MenuItem[];
}

const auth = useAuthStore();
const router = useRouter();
const theme = useTheme();
const drawer = ref(true);

const dark = computed(() => theme.global.name.value === 'motorixDark');

function toggleTheme(): void {
  theme.global.name.value = dark.value ? 'motorixLight' : 'motorixDark';
}

const groups = computed<MenuGroup[]>(() => [
  {
    title: 'عام',
    icon: 'mdi-view-dashboard-outline',
    items: [{ title: 'لوحة الأرباح', icon: 'mdi-chart-line', to: '/', permission: 'AccountingView' }],
  },
  {
    title: 'المعرض',
    icon: 'mdi-car-multiple',
    items: [
      { title: 'السيارات', icon: 'mdi-car', to: '/cars', permission: 'CarsView' },
      { title: 'العملاء', icon: 'mdi-account-group', to: '/customers', permission: 'CustomersView' },
    ],
  },
  {
    title: 'المالية',
    icon: 'mdi-cash-multiple',
    items: [
      { title: 'الخزائن', icon: 'mdi-safe', to: '/treasury', permission: 'TreasuryView' },
      { title: 'الصرافة', icon: 'mdi-swap-horizontal', to: '/exchange', permission: 'AccountingView' },
    ],
  },
  {
    title: 'المشتريات والتكاليف',
    icon: 'mdi-truck-outline',
    items: [
      { title: 'الموردون', icon: 'mdi-domain', to: '/purchases/suppliers', permission: 'AccountingView' },
      { title: 'فواتير الشراء', icon: 'mdi-file-document-outline', to: '/purchases/invoices', permission: 'AccountingView' },
      { title: 'دفعات الموردين', icon: 'mdi-cash-minus', to: '/purchases/payments', permission: 'AccountingView' },
      { title: 'مستندات التكلفة', icon: 'mdi-scale-balance', to: '/costs', permission: 'AccountingView' },
      { title: 'تكلفة السيارة', icon: 'mdi-calculator', to: '/costs/car-cost', permission: 'AccountingView' },
    ],
  },
  {
    title: 'التشغيل',
    icon: 'mdi-wrench-outline',
    items: [
      { title: 'أوامر الصيانة', icon: 'mdi-wrench', to: '/maintenance', permission: 'AccountingView' },
      { title: 'مراكز الصيانة', icon: 'mdi-office-building-outline', to: '/maintenance/centers', permission: 'AccountingView' },
      { title: 'المصروفات', icon: 'mdi-receipt', to: '/expenses', permission: 'ExpensesView' },
      { title: 'تصنيفات المصروفات', icon: 'mdi-tag-outline', to: '/expenses/categories', permission: 'ExpensesView' },
    ],
  },
  {
    title: 'المبيعات',
    icon: 'mdi-handshake-outline',
    items: [
      { title: 'المبيعات', icon: 'mdi-cart-outline', to: '/sales', permission: 'SalesView' },
      { title: 'التحصيلات', icon: 'mdi-cash-plus', to: '/sales/collections', permission: 'SalesView' },
    ],
  },
  {
    title: 'التقارير',
    icon: 'mdi-chart-box-outline',
    items: [
      { title: 'تقرير الربح', icon: 'mdi-chart-areaspline', to: '/reports/profit', permission: 'AccountingView' },
      { title: 'التكلفة النقدية', icon: 'mdi-cash-sync', to: '/reports/cash-cost', permission: 'AccountingView' },
      { title: 'فروقات العملة', icon: 'mdi-currency-usd', to: '/reports/fx', permission: 'AccountingView' },
      { title: 'دفتر المستندات', icon: 'mdi-book-open-page-variant', to: '/reports/documents', permission: 'AccountingView' },
      { title: 'الفترات المحاسبية', icon: 'mdi-calendar-lock', to: '/reports/periods', permission: 'AccountingView' },
    ],
  },
  {
    title: 'السوق والثقة',
    icon: 'mdi-storefront-outline',
    items: [
      { title: 'إدارة المشاركات', icon: 'mdi-share-variant-outline', to: '/sharing', permission: 'SharingManage' },
      { title: 'تحليلات السوق', icon: 'mdi-chart-donut', to: '/market/analytics' },
      { title: 'توثيق المعرض', icon: 'mdi-shield-check-outline', to: '/verification', permission: '__owner__' },
    ],
  },
]);

const visibleGroups = computed(() =>
  groups.value
    .map((group) => ({
      ...group,
      items: group.items.filter((item) => {
        if (!item.permission) {
          return true;
        }
        if (item.permission === '__owner__') {
          return auth.me?.role === 'Owner';
        }
        return auth.can(item.permission);
      }),
    }))
    .filter((group) => group.items.length > 0),
);

async function logout(): Promise<void> {
  await auth.logout();
  await router.push({ name: 'login' });
}
</script>

<template>
  <v-navigation-drawer v-model="drawer" :permanent="$vuetify.display.mdAndUp" width="270">
    <div class="pa-4 d-flex align-center ga-3">
      <v-icon icon="mdi-motorbike" size="34" color="secondary" />
      <div>
        <div class="text-h6 font-weight-bold">Motorix</div>
        <div class="text-caption text-medium-emphasis">{{ auth.me?.tenantName ?? 'إدارة المعرض' }}</div>
      </div>
    </div>
    <v-divider />
    <v-list v-for="group in visibleGroups" :key="group.title" density="compact" nav class="py-1">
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
      نظام إدارة المعارض — <span class="gold-text">Motorix</span>
    </v-toolbar-title>
    <v-spacer />
    <v-btn icon variant="text" :title="dark ? 'الوضع الفاتح' : 'الوضع الداكن'" @click="toggleTheme">
      <v-icon :icon="dark ? 'mdi-white-balance-sunny' : 'mdi-moon-waning-crescent'" />
    </v-btn>
    <v-menu>
      <template #activator="{ props }">
        <v-btn variant="text" v-bind="props" prepend-icon="mdi-account-circle-outline">
          {{ auth.me?.username }}
          <v-chip size="x-small" class="ms-2" color="secondary" variant="tonal">{{ auth.me?.role }}</v-chip>
        </v-btn>
      </template>
      <v-list density="compact">
        <v-list-item :subtitle="auth.me?.email">
          <template #title>{{ auth.me?.username }}</template>
        </v-list-item>
        <v-divider class="my-1" />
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
