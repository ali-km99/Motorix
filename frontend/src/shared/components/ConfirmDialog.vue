<script setup lang="ts">
defineProps<{
  modelValue: boolean;
  title: string;
  message?: string;
  confirmText?: string;
  confirmColor?: string;
  loading?: boolean;
}>();

const emit = defineEmits<{
  (event: 'update:modelValue', value: boolean): void;
  (event: 'confirm'): void;
}>();
</script>

<template>
  <v-dialog :model-value="modelValue" max-width="440" @update:model-value="emit('update:modelValue', $event)">
    <v-card>
      <v-card-title class="text-h6">{{ title }}</v-card-title>
      <v-card-text>
        <slot>
          <div v-if="message">{{ message }}</div>
        </slot>
      </v-card-text>
      <v-card-actions>
        <v-spacer />
        <v-btn variant="text" @click="emit('update:modelValue', false)">إلغاء</v-btn>
        <v-btn :color="confirmColor ?? 'primary'" :loading="loading" @click="emit('confirm')">
          {{ confirmText ?? 'تأكيد' }}
        </v-btn>
      </v-card-actions>
    </v-card>
  </v-dialog>
</template>
