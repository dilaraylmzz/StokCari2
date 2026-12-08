<script setup lang="ts">
    const { user, selectedCompanyId, isAdmin, logout } = useAuth()
    // Şirket listesi seçili şirketten bağımsız olmalı: X-Company-Id gönderilmez
    const api = useApi({ withCompany: false })

    // Şirket listesi yalnızca Admin için yüklenir (GET /api/companies yalnızca Admin'e açık)
    const { data: companies } = await useAsyncData('layout-companies',
        () => isAdmin.value
            ? api<{ items: { id: string; name: string; isActive: boolean }[] }>('/api/companies', { query: { pageSize: 100 } })
            : Promise.resolve(null))

    // Pasif şirketler seçicide gösterilmez: pasif şirkete yeni kayıt eklenmesin
    const activeCompanies = computed(() => companies.value?.items.filter(c => c.isActive) ?? [])

    // Çerezde pasif (ya da silinmiş) bir şirket seçili kalmışsa seçimi temizle
    watch(activeCompanies, list => {
        if (selectedCompanyId.value && !list.some(c => c.id === selectedCompanyId.value))
            selectedCompanyId.value = null
    }, { immediate: true })

    // Şirket değişince açık sayfadaki veriler yeni şirkete göre yeniden yüklenir
    watch(selectedCompanyId, () => refreshNuxtData())
</script>

<template>
    <div>
        <header class="topbar">
            <nav>
                <strong class="brand">StokCari</strong>
                <NuxtLink to="/">Ana sayfa</NuxtLink>
                <NuxtLink to="/stocks">Stoklar</NuxtLink>
                <NuxtLink to="/accounts">Cariler</NuxtLink>
                <NuxtLink to="/receipts">Fişler</NuxtLink>
                <NuxtLink v-if="isAdmin" to="/admin/companies">Şirketler</NuxtLink>
                <NuxtLink v-if="isAdmin" to="/admin/users">Kullanıcılar</NuxtLink>
                <NuxtLink v-if="isAdmin" to="/admin/receipt-series">Seriler</NuxtLink>
            </nav>
            <div class="user">
                <Select v-if="isAdmin" v-model="selectedCompanyId" :options="activeCompanies"
                        option-label="name" option-value="id" placeholder="Tüm şirketler" show-clear
                        class="company-select" />
                <span><i class="pi pi-user" /> {{ user?.username }}</span>
                <Button icon="pi pi-sign-out" label="Çıkış" severity="secondary" text @click="logout" />
            </div>
        </header>

        <main class="content">
            <slot />
        </main>
    </div>
</template>

<style scoped>
    .company-select {
        min-width: 14rem;
    }
    .topbar {
        display: flex;
        justify-content: space-between;
        align-items: center;
        padding: 0.5rem 1.5rem;
        background: #fff;
        border-bottom: 1px solid #e2e8f0;
    }

    nav {
        display: flex;
        align-items: center;
        gap: 1.25rem;
    }

        nav a {
            color: #475569;
            text-decoration: none;
        }

            nav a.router-link-exact-active {
                color: #10b981;
                font-weight: 600;
            }
    /* açık olan sayfa */
    .brand {
        font-size: 1.1rem;
    }

    .user {
        display: flex;
        align-items: center;
        gap: 0.5rem;
    }

    .content {
        padding: 1.5rem;
    }
</style>