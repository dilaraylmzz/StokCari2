// Her sayfa geçişinde çalışır: giriş yapılmamışsa /login sayfasına yönlendirir.
export default defineNuxtRouteMiddleware((to) => {
    const { isLoggedIn } = useAuth()

    if (!isLoggedIn.value && to.path !== '/login')
        return navigateTo('/login')

    // Giriş yapmış kullanıcı tekrar giriş sayfasına gitmesin
    if (isLoggedIn.value && to.path === '/login')
        return navigateTo('/')
})