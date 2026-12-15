import { ref } from 'vue';
import { apiGet } from '../../core/api/client';
import type { PagedResult } from '../../core/api/envelope';
import type {
  CarDto,
  CarStatusItem,
  CashboxDto,
  CustomerDto,
  ExpenseCategoryDto,
  MaintenanceCenterDto,
  SupplierDto,
} from '../../core/api/types';

/**
 * بيانات مرجعية للقوائم المنسدلة — تُحمَّل عند أول استعمال (ذاكرة مؤقتة بسيطة لكل جلسة).
 */
export function useLookups() {
  const cars = ref<CarDto[]>([]);
  const customers = ref<CustomerDto[]>([]);
  const suppliers = ref<SupplierDto[]>([]);
  const cashboxes = ref<CashboxDto[]>([]);
  const categories = ref<ExpenseCategoryDto[]>([]);
  const centers = ref<MaintenanceCenterDto[]>([]);
  const carStatuses = ref<CarStatusItem[]>([]);
  const loading = ref(false);
  const loaded = ref(false);

  async function load(force = false): Promise<void> {
    if (loaded.value && !force) {
      return;
    }
    loading.value = true;
    try {
      const [carsPage, customersPage, suppliersList, cashboxList, categoryList, centerList, statusList] = await Promise.all([
        apiGet<PagedResult<CarDto>>('/api/v1/cars', { page: 1, pageSize: 50 }),
        apiGet<PagedResult<CustomerDto>>('/api/v1/customers', { page: 1, pageSize: 50 }),
        apiGet<SupplierDto[]>('/api/v1/finance/suppliers'),
        apiGet<CashboxDto[]>('/api/v1/finance/cashboxes'),
        apiGet<ExpenseCategoryDto[]>('/api/v1/finance/expense-categories'),
        apiGet<MaintenanceCenterDto[]>('/api/v1/finance/maintenance-centers'),
        apiGet<CarStatusItem[]>('/api/v1/cars/statuses'),
      ]);
      cars.value = carsPage.items;
      customers.value = customersPage.items;
      suppliers.value = suppliersList;
      cashboxes.value = cashboxList;
      categories.value = categoryList;
      centers.value = centerList;
      carStatuses.value = statusList;
      loaded.value = true;
    } finally {
      loading.value = false;
    }
  }

  return { cars, customers, suppliers, cashboxes, categories, centers, carStatuses, loading, load };
}
