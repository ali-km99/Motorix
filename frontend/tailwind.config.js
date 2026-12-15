/** @type {import('tailwindcss').Config} */
export default {
  content: ['./index.html', './src/**/*.{vue,ts}'],
  // Vuetify يدير التنسيقات الأساسية — نعطل preflight لتجنب تعارضه معها.
  corePlugins: {
    preflight: false,
  },
  theme: {
    extend: {
      colors: {
        navy: {
          DEFAULT: '#1B2A4A',
          dark: '#111C33',
          deep: '#0C1526',
        },
        gold: {
          DEFAULT: '#C9A227',
          light: '#E3C25E',
        },
      },
      fontFamily: {
        cairo: ['Cairo', 'sans-serif'],
      },
    },
  },
  plugins: [],
};
