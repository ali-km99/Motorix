<script setup lang="ts">
import { computed } from 'vue';
import { ApiRequestError } from '../../core/api/envelope';

const props = defineProps<{ error: unknown; title?: string }>();

const message = computed(() => {
  if (props.error instanceof ApiRequestError) {
    return props.error.message;
  }
  if (props.error instanceof Error) {
    return props.error.message;
  }
  return props.error ? String(props.error) : '';
});

const details = computed(() => (props.error instanceof ApiRequestError ? props.error.details : undefined));
</script>

<template>
  <v-alert v-if="error" type="error" variant="tonal" density="compact" class="mb-4" :title="title ?? 'حدث خطأ'">
    <div>{{ message }}</div>
    <ul v-if="details" class="mt-1 ms-4">
      <li v-for="(msgs, field) in details" :key="field">
        <strong>{{ field }}:</strong> {{ (msgs as string[]).join('، ') }}
      </li>
    </ul>
  </v-alert>
</template>
