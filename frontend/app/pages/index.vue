<script setup lang="ts">
    const { user } = useAuth()
    const api = useApi()

    // Backend sayfalı sonuç döner: { items, totalCount, pageNumber, pageSize }
    const { data: stocks } = await useAsyncData('home-stocks',
        () => api<{ totalCount: number }>('/api/stocks', { query: { pageSize: 1 } }))
</script>

<template>
    <div>
        <h1>StokCari</h1>
        <p>Hoş geldin, <strong>{{ user?.username }}</strong> ({{ user?.role }})</p>
        <p>Toplam stok kartı: <strong>{{ stocks?.totalCount ?? '…' }}</strong></p>
        
    </div>
</template>