<script setup lang="ts">
import { computed } from 'vue';
import { DOC_STATUS_COLOR, docStatusLabel } from '../utils/labels';

const props = defineProps<{ status: number | null | undefined }>();
const label = computed(() => docStatusLabel(props.status));
const color = computed(() => (props.status == null ? 'default' : (DOC_STATUS_COLOR[props.status] ?? 'default')));
</script>

<template>
  <v-chip size="small" :color="color" variant="tonal">{{ label }}</v-chip>
</template>
