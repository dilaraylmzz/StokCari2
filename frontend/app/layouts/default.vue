<script setup lang="ts">
    const { user, selectedCompanyId, isAdmin, logout } = useAuth()
    const route = useRoute()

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

    // ---- Menü

    // Herkesin gördüğü bölüm
    const mainMenu = [
        { to: '/', label: 'Ana sayfa', icon: 'pi pi-home' },
        { to: '/stocks', label: 'Stoklar', icon: 'pi pi-box' },
        { to: '/accounts', label: 'Cariler', icon: 'pi pi-users' },
        { to: '/receipts', label: 'Fişler', icon: 'pi pi-receipt' }
    ]

    // Yalnızca Admin'in gördüğü "Yönetim" bölümü
    const adminMenu = [
        { to: '/admin/companies', label: 'Şirketler', icon: 'pi pi-building' },
        { to: '/admin/users', label: 'Kullanıcılar', icon: 'pi pi-user-edit' },
        { to: '/admin/receipt-series', label: 'Fiş serileri', icon: 'pi pi-hashtag' }
    ]

    // Üst çubuktaki konum bilgisi: açık sayfanın menüdeki adı
    const pageTitle = computed(() =>
        [...mainMenu, ...adminMenu].find(m => m.to === route.path)?.label ?? '')

    // Avatar için kullanıcı adının baş harfi
    const initial = computed(() => user.value?.username?.charAt(0).toUpperCase() ?? '?')
</script>

<template>
    <div class="shell">
        <!-- Sol menü -->
        <aside class="sidebar">
            <NuxtLink to="/" class="brand">
                <span class="logo"><i class="pi pi-warehouse" /></span>
                <span>StokCari</span>
            </NuxtLink>

            <nav class="menu">
                <NuxtLink v-for="m in mainMenu" :key="m.to" :to="m.to" class="menu-item">
                    <i :class="m.icon" />
                    <span>{{ m.label }}</span>
                </NuxtLink>

                <template v-if="isAdmin">
                    <div class="menu-section">Yönetim</div>
                    <NuxtLink v-for="m in adminMenu" :key="m.to" :to="m.to" class="menu-item">
                        <i :class="m.icon" />
                        <span>{{ m.label }}</span>
                    </NuxtLink>
                </template>
            </nav>

            <!-- Alt kısım: kullanıcı kartı -->
            <div class="user-card">
                <span class="avatar">{{ initial }}</span>
                <div class="user-info">
                    <strong>{{ user?.username }}</strong>
                    <small>{{ isAdmin ? 'Yönetici' : 'Kullanıcı' }}</small>
                </div>
                <Button icon="pi pi-sign-out" text rounded aria-label="Çıkış" class="logout" @click="logout" />
            </div>
        </aside>

        <!-- Sağ taraf: üst çubuk ve sayfa içeriği -->
        <div class="main">
            <header class="topbar">
                <div class="crumb">
                    <span>StokCari</span>
                    <template v-if="pageTitle">
                        <i class="pi pi-angle-right" />
                        <strong>{{ pageTitle }}</strong>
                    </template>
                </div>

                <div v-if="isAdmin" class="company">
                    <i class="pi pi-building" />
                    <Select v-model="selectedCompanyId" :options="activeCompanies" option-label="name"
                            option-value="id" placeholder="Tüm şirketler" show-clear class="company-select" />
                </div>
            </header>

            <main class="content">
                <slot />
            </main>
        </div>
    </div>
</template>

<style scoped>
    .shell {
        display: flex;
        min-height: 100vh;
    }

    /* ---- Sol menü */

    .sidebar {
        position: sticky;
        top: 0;
        height: 100vh;
        width: 250px;
        flex-shrink: 0;
        display: flex;
        flex-direction: column;
        padding: 1.25rem 0.875rem;
        background: linear-gradient(180deg, #1e1b4b 0%, #312e81 100%);
        color: #c7d2fe;
    }

    .brand {
        display: flex;
        align-items: center;
        gap: 0.75rem;
        padding: 0.25rem 0.5rem 1.5rem;
        color: #fff;
        font-size: 1.25rem;
        font-weight: 700;
        text-decoration: none;
    }

    .logo {
        display: grid;
        place-items: center;
        width: 2.5rem;
        height: 2.5rem;
        border-radius: 10px;
        background: linear-gradient(135deg, #818cf8, #6366f1);
        box-shadow: 0 4px 12px rgba(99, 102, 241, 0.45);
    }

    .menu {
        flex: 1;
        display: flex;
        flex-direction: column;
        gap: 0.25rem;
        overflow-y: auto;
    }

    .menu-section {
        margin: 1.25rem 0.75rem 0.5rem;
        font-size: 0.7rem;
        font-weight: 700;
        letter-spacing: 0.08em;
        text-transform: uppercase;
        color: #818cf8;
    }

    .menu-item {
        position: relative;
        display: flex;
        align-items: center;
        gap: 0.75rem;
        padding: 0.65rem 0.75rem;
        border-radius: 8px;
        color: #c7d2fe;
        text-decoration: none;
        font-weight: 500;
        transition: background 0.15s, color 0.15s;
    }

        .menu-item:hover {
            background: rgba(255, 255, 255, 0.06);
            color: #fff;
        }

        /* Açık olan sayfa: Nuxt bu sınıfı kendisi ekler */
        .menu-item.router-link-exact-active {
            background: rgba(255, 255, 255, 0.12);
            color: #fff;
        }

            .menu-item.router-link-exact-active::before {
                content: '';
                position: absolute;
                left: -0.875rem;
                top: 20%;
                bottom: 20%;
                width: 4px;
                border-radius: 0 4px 4px 0;
                background: #a5b4fc;
            }

    .user-card {
        display: flex;
        align-items: center;
        gap: 0.75rem;
        padding: 0.75rem;
        border-radius: 10px;
        background: rgba(255, 255, 255, 0.08);
    }

    .avatar {
        display: grid;
        place-items: center;
        width: 2.25rem;
        height: 2.25rem;
        flex-shrink: 0;
        border-radius: 50%;
        background: #6366f1;
        color: #fff;
        font-weight: 700;
    }

    .user-info {
        flex: 1;
        display: flex;
        flex-direction: column;
        min-width: 0;
        color: #fff;
    }

        .user-info small {
            color: #a5b4fc;
        }

    .logout {
        color: #c7d2fe !important;
    }

    /* ---- Sağ taraf */

    .main {
        flex: 1;
        min-width: 0;
        display: flex;
        flex-direction: column;
    }

    .topbar {
        position: sticky;
        top: 0;
        z-index: 10;
        display: flex;
        justify-content: space-between;
        align-items: center;
        gap: 1rem;
        height: 64px;
        padding: 0 1.75rem;
        background: rgba(255, 255, 255, 0.9);
        backdrop-filter: blur(8px);
        border-bottom: 1px solid var(--app-border);
    }

    .crumb {
        display: flex;
        align-items: center;
        gap: 0.5rem;
        color: var(--app-muted);
    }

        .crumb strong {
            color: var(--app-text);
        }

        .crumb .pi {
            font-size: 0.75rem;
        }

    .company {
        display: flex;
        align-items: center;
        gap: 0.5rem;
        color: var(--app-muted);
    }

    .company-select {
        min-width: 15rem;
    }

    .content {
        flex: 1;
        width: 100%;
        max-width: 1400px;
        padding: 1.75rem;
    }
</style>