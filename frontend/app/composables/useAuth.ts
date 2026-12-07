// Giriş yapan kullanıcının token'ı ve bilgileri çerezde (cookie) tutulur; sayfa yenilense de kaybolmaz.
export interface AuthUser {
    userId: string
    username: string
    role: 'Admin' | 'User'
    companyId: string | null
}

interface LoginResponse extends AuthUser {
    token: string
    expiresAt: string
}

// useCookie her çağrıda ayrı bir kopya döndürür; kopyalar birbirini geç görür.
// Bu yüzden durum bir kez oluşturulur ve bütün bileşenler aynı kopyayı paylaşır.
// (Uygulama yalnızca tarayıcıda çalıştığı için, ssr: false, kullanıcılar arasında paylaşım riski yoktur.)
let auth: ReturnType<typeof createAuth> | undefined

export function useAuth() {
    return auth ??= createAuth()
}

function createAuth() {
    const token = useCookie<string | null>('stokcari_token', { sameSite: 'strict' })
    const user = useCookie<AuthUser | null>('stokcari_user', { sameSite: 'strict' })
    // Admin'in işlem yaptığı şirket (X-Company-Id). Boşsa Admin tüm şirketleri görür.
    const selectedCompanyId = useCookie<string | null>('stokcari_company', { sameSite: 'strict' })

    const isLoggedIn = computed(() => !!token.value)
    const isAdmin = computed(() => user.value?.role === 'Admin')

    async function login(username: string, password: string) {
        const res = await $fetch<LoginResponse>('/api/auth/login', {
            method: 'POST',
            body: { username, password }
        })
        token.value = res.token
        user.value = { userId: res.userId, username: res.username, role: res.role, companyId: res.companyId }
    }

    function logout() {
        token.value = null
        user.value = null
        selectedCompanyId.value = null
        return navigateTo('/login')
    }

    return { token, user, selectedCompanyId, isLoggedIn, isAdmin, login, logout }
}