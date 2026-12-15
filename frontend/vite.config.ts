/// <reference types="vitest/config" />
import { defineConfig } from 'vite';
import vue from '@vitejs/plugin-vue';
import { fileURLToPath, URL } from 'node:url';

// Vite + Vitest — Motorix showroom frontend (docs/04: Vue 3 + TS + Vuetify 3 + Tailwind + Pinia).
export default defineConfig({
  plugins: [vue()],
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url)),
    },
  },
  server: {
    port: 5173,
    proxy: {
      // التطوير المحلي: /api يُحوَّل إلى الباك (غيّره عبر VITE_API_PROXY).
      '/api': {
        target: process.env.VITE_API_PROXY ?? 'http://localhost:5080',
        changeOrigin: true,
      },
    },
  },
  test: {
    environment: 'happy-dom',
    globals: true,
    include: ['src/**/__tests__/**/*.spec.ts'],
  },
  build: {
    // Vuetify معزول في حزمة خاصة — الحد مرفوع لأن حجمها الطبيعي فوق 500KB.
    chunkSizeWarningLimit: 700,
    rollupOptions: {
      output: {
        // تقطيع Vuetify لوحده لتبقى الحزم الرئيسية صغيرة.
        manualChunks: {
          vuetify: ['vuetify', 'vuetify/components', 'vuetify/directives'],
        },
      },
    },
  },
});
