import 'vuetify/styles';
import '@mdi/font/css/materialdesignicons.css';
import { createVuetify } from 'vuetify';
import { ar } from 'vuetify/locale';
import * as components from 'vuetify/components';
import * as directives from 'vuetify/directives';

// الهوية: Navy/Gold + Cairo + RTL + Dark (docs/04).
export const motorixLight = {
  dark: false,
  colors: {
    primary: '#1B2A4A',
    secondary: '#C9A227',
    surface: '#F7F8FB',
    background: '#EEF1F7',
    accent: '#C9A227',
    error: '#C0392B',
    success: '#1E8449',
    warning: '#B7770A',
    info: '#2471A3',
  },
};

export const motorixDark = {
  dark: true,
  colors: {
    primary: '#24406E',
    secondary: '#C9A227',
    surface: '#16223B',
    background: '#0C1526',
    accent: '#E3C25E',
    error: '#E74C3C',
    success: '#27AE60',
    warning: '#E1A93B',
    info: '#3498DB',
  },
};

export default createVuetify({
  components,
  directives,
  locale: {
    locale: 'ar',
    rtl: { ar: true },
    messages: { ar },
  },
  theme: {
    defaultTheme: 'motorixDark',
    themes: {
      motorixLight,
      motorixDark,
    },
  },
  defaults: {
    VBtn: { rounded: 'lg' },
    VCard: { rounded: 'lg' },
    VTextField: { variant: 'outlined', density: 'comfortable' },
    VSelect: { variant: 'outlined', density: 'comfortable' },
    VTextarea: { variant: 'outlined', density: 'comfortable' },
    VAutocomplete: { variant: 'outlined', density: 'comfortable' },
    VTable: { density: 'comfortable' },
  },
});
