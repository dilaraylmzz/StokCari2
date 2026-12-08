// Yalnızca Admin'in girebileceği sayfalar için: definePageMeta({ middleware: 'admin' })
export default defineNuxtRouteMiddleware(() => {
    const { isAdmin } = useAuth()
    if (!isAdmin.value) return navigateTo('/')
})