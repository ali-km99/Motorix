import { createRouter, createWebHistory, type RouteRecordRaw } from 'vue-router';
import { useAuthStore } from '../core/auth/store';

const MainLayout = () => import('../layouts/MainLayout.vue');

/** حارس المسارات: المصادقة + الصلاحية (المالك يتجاوز — كما في الباك). */
function guard(permission?: string) {
  return async () => {
    const auth = useAuthStore();
    if (!auth.isAuthenticated) {
      const restored = await auth.restore();
      if (!restored) {
        return { name: 'login' };
      }
    }
    if (permission && !auth.can(permission)) {
      return { name: 'dashboard' };
    }
    return true;
  };
}

const routes: RouteRecordRaw[] = [
  { path: '/login', name: 'login', component: () => import('../features/auth/LoginPage.vue') },
  {
    path: '/',
    component: MainLayout,
    beforeEnter: guard(),
    children: [
      { path: '', name: 'dashboard', component: () => import('../features/dashboard/DashboardPage.vue'), beforeEnter: guard('AccountingView') },

      { path: 'cars', name: 'cars', component: () => import('../features/cars/CarsPage.vue'), beforeEnter: guard('CarsView') },
      { path: 'cars/new', name: 'car-new', component: () => import('../features/cars/CarFormPage.vue'), beforeEnter: guard('CarsCreate') },
      { path: 'cars/:id(\\d+)', name: 'car-detail', component: () => import('../features/cars/CarFormPage.vue'), beforeEnter: guard('CarsView') },
      { path: 'customers', name: 'customers', component: () => import('../features/cars/CustomersPage.vue'), beforeEnter: guard('CustomersView') },

      { path: 'treasury', name: 'treasury', component: () => import('../features/treasury/CashboxesPage.vue'), beforeEnter: guard('TreasuryView') },
      { path: 'treasury/:id(\\d+)', name: 'cashbox-detail', component: () => import('../features/treasury/CashboxDetailPage.vue'), beforeEnter: guard('TreasuryView') },

      { path: 'exchange', name: 'exchange', component: () => import('../features/exchange/ExchangePage.vue'), beforeEnter: guard('AccountingView') },

      { path: 'purchases/suppliers', name: 'suppliers', component: () => import('../features/purchases/SuppliersPage.vue'), beforeEnter: guard('AccountingView') },
      { path: 'purchases/invoices', name: 'purchase-invoices', component: () => import('../features/purchases/PurchaseInvoicesPage.vue'), beforeEnter: guard('AccountingView') },
      { path: 'purchases/invoices/new', name: 'purchase-invoice-new', component: () => import('../features/purchases/PurchaseInvoiceFormPage.vue'), beforeEnter: guard('PurchasesManage') },
      { path: 'purchases/payments', name: 'payments', component: () => import('../features/purchases/PaymentsPage.vue'), beforeEnter: guard('AccountingView') },

      { path: 'costs', name: 'cost-documents', component: () => import('../features/costs/CostDocumentsPage.vue'), beforeEnter: guard('AccountingView') },
      { path: 'costs/new', name: 'cost-document-new', component: () => import('../features/costs/CostDocumentFormPage.vue'), beforeEnter: guard('CostsManage') },
      { path: 'costs/car-cost', name: 'car-cost', component: () => import('../features/costs/CarCostPage.vue'), beforeEnter: guard('AccountingView') },

      { path: 'maintenance', name: 'maintenance-orders', component: () => import('../features/maintenance/MaintenanceOrdersPage.vue'), beforeEnter: guard('AccountingView') },
      { path: 'maintenance/new', name: 'maintenance-order-new', component: () => import('../features/maintenance/MaintenanceOrderFormPage.vue'), beforeEnter: guard('CostsManage') },
      { path: 'maintenance/centers', name: 'maintenance-centers', component: () => import('../features/maintenance/MaintenanceCentersPage.vue'), beforeEnter: guard('AccountingView') },

      { path: 'expenses', name: 'expenses', component: () => import('../features/expenses/ExpensesPage.vue'), beforeEnter: guard('ExpensesView') },
      { path: 'expenses/new', name: 'expense-new', component: () => import('../features/expenses/ExpenseFormPage.vue'), beforeEnter: guard('ExpensesCreate') },
      { path: 'expenses/categories', name: 'expense-categories', component: () => import('../features/expenses/ExpenseCategoriesPage.vue'), beforeEnter: guard('ExpensesView') },

      { path: 'sales', name: 'sales', component: () => import('../features/sales/SalesPage.vue'), beforeEnter: guard('SalesView') },
      { path: 'sales/new', name: 'sale-new', component: () => import('../features/sales/SaleFormPage.vue'), beforeEnter: guard('SalesCreate') },
      { path: 'sales/collections', name: 'collections', component: () => import('../features/sales/CollectionsPage.vue'), beforeEnter: guard('SalesView') },

      { path: 'reports/profit', name: 'profit-report', component: () => import('../features/reports/ProfitReportPage.vue'), beforeEnter: guard('AccountingView') },
      { path: 'reports/cash-cost', name: 'cash-cost-report', component: () => import('../features/reports/CashCostReportPage.vue'), beforeEnter: guard('AccountingView') },
      { path: 'reports/fx', name: 'fx-report', component: () => import('../features/reports/FxReportPage.vue'), beforeEnter: guard('AccountingView') },
      { path: 'reports/documents', name: 'documents-ledger', component: () => import('../features/reports/DocumentsLedgerPage.vue'), beforeEnter: guard('AccountingView') },
      { path: 'reports/periods', name: 'periods', component: () => import('../features/reports/PeriodsPage.vue'), beforeEnter: guard('AccountingView') },
    ],
  },
  { path: '/:pathMatch(.*)*', redirect: '/' },
];

export const router = createRouter({
  history: createWebHistory(),
  routes,
});
