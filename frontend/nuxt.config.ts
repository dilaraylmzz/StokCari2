import Aura from '@primeuix/themes/aura'
import { definePreset } from '@primeuix/themes'

// Aura temasının ana rengini indigo yapan kendi temamız.
// {indigo.500} gibi ifadeler temanın renk paletine başvurur.
const StokCariTheme = definePreset(Aura, {
    semantic: {
        primary: {
            50: '{indigo.50}',
            100: '{indigo.100}',
            200: '{indigo.200}',
            300: '{indigo.300}',
            400: '{indigo.400}',
            500: '{indigo.500}',
            600: '{indigo.600}',
            700: '{indigo.700}',
            800: '{indigo.800}',
            900: '{indigo.900}',
            950: '{indigo.950}'
        }
    }
})

// https://nuxt.com/docs/api/configuration/nuxt-config
export default defineNuxtConfig({
    compatibilityDate: '2025-07-15',
    devtools: { enabled: true },
    ssr: false,

    modules: ['@primevue/nuxt-module'],

    primevue: {
        options: {
            theme: {
                preset: StokCariTheme,
                // Koyu mod yalnızca sayfada .app-dark sınıfı varsa açılır (yani şimdilik hiç);
                // böylece bilgisayar koyu moddayken bileşenler koyu, sayfa açık kalmaz.
                options: { darkModeSelector: '.app-dark' }
            }
        }
    },

    css: ['primeicons/primeicons.css', '~/assets/css/main.css'],
    // /api ile başlayan istekler StokCari backend'ine iletilir (CORS gerekmez)
    routeRules: {
        '/api/**': { proxy: 'http://localhost:5080/api/**' }
    }
})