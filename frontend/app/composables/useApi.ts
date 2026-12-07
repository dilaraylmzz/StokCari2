// Backend'e yetkili istek atar: token'ı Authorization başlığına, Admin'in seçtiği şirketi X-Company-Id başlığına ekler.
// 401 gelirse çıkış yaptırır.
// withCompany: false → X-Company-Id gönderilmez (ör. şirket seçicinin kendi listesi seçimden etkilenmemeli).
export function useApi(options: { withCompany?: boolean } = {}) {
    const withCompany = options.withCompany ?? true
    const { token, selectedCompanyId, isAdmin, logout } = useAuth()

    return $fetch.create({
        onRequest({ options }) {
            if (token.value)
                options.headers.set('Authorization', `Bearer ${token.value}`)
            if (withCompany && isAdmin.value && selectedCompanyId.value)
                options.headers.set('X-Company-Id', selectedCompanyId.value)
        },
        async onResponseError({ response }) {
            if (response.status === 401)
                await logout()
        }
    })
}