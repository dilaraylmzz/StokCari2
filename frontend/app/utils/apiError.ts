// Backend hata yanıtını (RFC 7807) kullanıcıya gösterilecek tek bir metne çevirir.
// 400 doğrulama hatası: { errors: { Code: ["..."], ... } }
// 409 / 404 gibi iş hataları: { title, detail }
export function apiErrorMessage(e: any): string {
    const data = e?.data
    if (data?.errors)
        return Object.values(data.errors).flat().join(' ')
    return data?.detail ?? data?.title ?? 'Beklenmeyen bir hata oluştu.'
}