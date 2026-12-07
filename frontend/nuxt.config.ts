import Aura from '@primeuix/themes/aura'

// https://nuxt.com/docs/api/configuration/nuxt-config
export default defineNuxtConfig({
    compatibilityDate: '2025-07-15',
    devtools: { enabled: true },
    ssr: false,

    modules: ['@primevue/nuxt-module'],

    // PrimeVue: Aura teması
    primevue: {
        options: {
            theme: { preset: Aura }
        }
    },

    css: ['primeicons/primeicons.css', '~/assets/css/main.css'],
    // /api ile başlayan istekler StokCari backend'ine iletilir (CORS gerekmez)
    routeRules: {
        '/api/**': { proxy: 'http://localhost:5080/api/**' }
    }
})