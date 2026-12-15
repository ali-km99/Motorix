<script setup lang="ts">
import type { PublicCarItem } from '../../core/api/types';
import { money } from '../../shared/utils/format';

defineProps<{ car: PublicCarItem }>();
</script>

<template>
  <v-card :to="{ name: 'car-public', params: { slug: car.slug } }" hover height="100%">
    <v-img :src="car.imageUrl ?? undefined" height="190" cover gradient="to bottom, rgba(0,0,0,0) 60%, rgba(0,0,0,.55)">
      <div class="d-flex justify-space-between align-start pa-3">
        <v-chip v-if="car.showroomVerified" size="small" color="secondary" prepend-icon="mdi-check-decagram">موثّق</v-chip>
      </div>
      <template #placeholder>
        <div class="d-flex align-center justify-center fill-height bg-navy-dark">
          <v-icon icon="mdi-car" size="42" color="grey-darken-1" />
        </div>
      </template>
    </v-img>
    <v-card-item>
      <v-card-title class="text-subtitle-1 font-weight-bold">{{ car.brand }} {{ car.model }} — {{ car.year }}</v-card-title>
      <v-card-subtitle class="d-flex align-center ga-2">
        <v-icon icon="mdi-store-outline" size="14" />
        {{ car.showroomName ?? '—' }}
        <span v-if="car.showroomCity">· {{ car.showroomCity }}</span>
      </v-card-subtitle>
    </v-card-item>
    <v-card-text class="pt-0">
      <div class="d-flex align-center justify-space-between">
        <span class="text-h6 gold-text font-weight-bold">{{ money(car.sellingPrice, car.listingCurrencyCode) }}</span>
        <v-chip size="x-small" variant="tonal">{{ car.condition ?? '—' }}</v-chip>
      </div>
      <div class="text-caption text-medium-emphasis mt-2 d-flex ga-3 flex-wrap">
        <span v-if="car.transmission"><v-icon icon="mdi-car-shift-pattern" size="12" /> {{ car.transmission }}</span>
        <span v-if="car.fuelType"><v-icon icon="mdi-fuel" size="12" /> {{ car.fuelType }}</span>
        <span v-if="car.mileage !== null"><v-icon icon="mdi-speedometer" size="12" /> {{ car.mileage }} {{ car.mileageUnit ?? '' }}</span>
      </div>
    </v-card-text>
  </v-card>
</template>
