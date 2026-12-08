<script setup lang="ts">
    type ReceiptType = 'Sale' | 'Purchase'
    type ReceiptStatus = 'Draft' | 'Approved' | 'Cancelled'

    interface Receipt {
        id: string
        docNo: string | null
        receiptDate: string
        type: ReceiptType
        status: ReceiptStatus
        accountName: string
        stockName: string
        totalAmount: number
    }

    interface PagedResult<T> {
        items: T[]
        totalCount: number
    }

    const { user, isAdmin, selectedCompanyId } = useAuth()
    const api = useApi()

    // Özet sayıları ve son fişler tek seferde, paralel istenir.
    // Sayılar için 1 kayıtlık sayfa istenir; yalnızca totalCount kullanılır.
    const { data: summary, status } = await useAsyncData('home-summary', async () => {
        const count = (url: string, query: Record<string, unknown> = {}) =>
            api<PagedResult<unknown>>(url, { query: { pageSize: 1, ...query } }).then(r => r.totalCount)

        const [stocks, accounts, drafts, approved, recent] = await Promise.all([
            count('/api/stocks'),
            count('/api/accounts'),
            count('/api/receipts', { status: 'Draft' }),
            count('/api/receipts', { status: 'Approved' }),
            api<PagedResult<Receipt>>('/api/receipts', { query: { pageSize: 5, sortBy: 'date', desc: true } })
        ])
        return { stocks, accounts, drafts, approved, recent: recent.items }
    })

    // Özet kartları: başlık, sayı, simge, renk ve tıklayınca gidilecek sayfa
    const cards = computed(() => [
        { label: 'Stok kartı', value: summary.value?.stocks, icon: 'pi pi-box', color: 'indigo', to: '/stocks' },
        { label: 'Cari', value: summary.value?.accounts, icon: 'pi pi-users', color: 'sky', to: '/accounts' },
        { label: 'Onay bekleyen fiş', value: summary.value?.drafts, icon: 'pi pi-clock', color: 'amber', to: '/receipts' },
        { label: 'Onaylı fiş', value: summary.value?.approved, icon: 'pi pi-check-circle', color: 'emerald', to: '/receipts' }
    ])

    const quickActions = [
        { label: 'Stoklar', text: 'Stok kartlarını yönet', icon: 'pi pi-box', to: '/stocks' },
        { label: 'Cariler', text: 'Müşteri ve tedarikçiler', icon: 'pi pi-users', to: '/accounts' },
        { label: 'Fişler', text: 'Alış / satış fişi oluştur', icon: 'pi pi-receipt', to: '/receipts' }
    ]

    // Günün saatine göre selamlama
    const greeting = computed(() => {
        const h = new Date().getHours()
        return h < 12 ? 'Günaydın' : h < 18 ? 'İyi günler' : 'İyi akşamlar'
    })

    const today = new Date().toLocaleDateString('tr-TR', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' })

    const money = new Intl.NumberFormat('tr-TR', { style: 'currency', currency: 'TRY' })
    const formatDate = (s: string) => new Date(s + 'T00:00:00').toLocaleDateString('tr-TR')

    const statusInfo: Record<ReceiptStatus, { label: string; severity: string }> = {
        Draft: { label: 'Taslak', severity: 'secondary' },
        Approved: { label: 'Onaylı', severity: 'success' },
        Cancelled: { label: 'İptal', severity: 'danger' }
    }
</script>

<template>
    <div class="home">
        <!-- Karşılama -->
        <div class="welcome">
            <div>
                <h1>{{ greeting }}, {{ user?.username }} 👋</h1>
                <p>
                    {{ today }}
                    <template v-if="isAdmin">
                        · {{ selectedCompanyId ? 'Seçili şirketin verileri' : 'Tüm şirketlerin verileri' }}
                    </template>
                </p>
            </div>
        </div>

        <!-- Özet kartları -->
        <div class="cards">
            <NuxtLink v-for="c in cards" :key="c.label" :to="c.to" class="stat" :class="c.color">
                <span class="stat-icon"><i :class="c.icon" /></span>
                <div>
                    <div class="stat-value">
                        <Skeleton v-if="status === 'pending'" width="3rem" height="1.75rem" />
                        <template v-else>
                            {{ c.value ?? '—' }}
                        </template>
                    </div>
                    <div class="stat-label">{{ c.label }}</div>
                </div>
            </NuxtLink>
        </div>

        <div class="grid">
            <!-- Son fişler -->
            <section class="panel">
                <div class="panel-head">
                    <h2>Son fişler</h2>
                    <NuxtLink to="/receipts" class="link">Tümünü gör <i class="pi pi-arrow-right" /></NuxtLink>
                </div>

                <DataTable :value="summary?.recent ?? []" :loading="status === 'pending'" class="recent">
                    <template #empty>
                        Henüz fiş yok.
                    </template>
                    <Column header="Belge no">
                        <template #body="{ data: row }">
                            {{ row.docNo ?? '—' }}
                        </template>
                    </Column>
                    <Column header="Tarih">
                        <template #body="{ data: row }">
                            {{ formatDate(row.receiptDate) }}
                        </template>
                    </Column>
                    <Column header="Tür">
                        <template #body="{ data: row }">
                            <span class="type" :class="row.type">
                                <i :class="row.type === 'Sale' ? 'pi pi-arrow-up-right' : 'pi pi-arrow-down-left'" />
                                {{ row.type === 'Sale' ? 'Satış' : 'Alış' }}
                            </span>
                        </template>
                    </Column>
                    <Column field="accountName" header="Cari" />
                    <Column header="Tutar">
                        <template #body="{ data: row }">
                            {{ money.format(row.totalAmount) }}
                        </template>
                    </Column>
                    <Column header="Durum">
                        <template #body="{ data: row }">
                            <Tag :value="statusInfo[row.status as ReceiptStatus].label"
                                 :severity="statusInfo[row.status as ReceiptStatus].severity" />
                        </template>
                    </Column>
                </DataTable>
            </section>

            <!-- Hızlı işlemler -->
            <section class="panel">
                <div class="panel-head">
                    <h2>Hızlı işlemler</h2>
                </div>
                <div class="actions">
                    <NuxtLink v-for="a in quickActions" :key="a.to" :to="a.to" class="action">
                        <span class="action-icon"><i :class="a.icon" /></span>
                        <div>
                            <strong>{{ a.label }}</strong>
                            <small>{{ a.text }}</small>
                        </div>
                        <i class="pi pi-angle-right arrow" />
                    </NuxtLink>
                </div>
            </section>
        </div>
    </div>
</template>

<style scoped>
    .welcome h1 {
        margin-bottom: 0.25rem;
    }

    .welcome p {
        margin: 0 0 1.75rem;
        color: var(--app-muted);
    }

    /* ---- Özet kartları */

    .cards {
        display: grid;
        grid-template-columns: repeat(auto-fit, minmax(220px, 1fr));
        gap: 1rem;
        margin-bottom: 1.5rem;
    }

    .stat {
        display: flex;
        align-items: center;
        gap: 1rem;
        padding: 1.25rem;
        background: var(--app-surface);
        border: 1px solid var(--app-border);
        border-radius: var(--app-radius);
        box-shadow: var(--app-shadow);
        color: inherit;
        text-decoration: none;
        transition: transform 0.15s, box-shadow 0.15s;
    }

        .stat:hover {
            transform: translateY(-2px);
            box-shadow: 0 8px 24px rgba(15, 23, 42, 0.1);
        }

    .stat-icon {
        display: grid;
        place-items: center;
        width: 3rem;
        height: 3rem;
        flex-shrink: 0;
        border-radius: 12px;
        font-size: 1.25rem;
    }

    /* Her kartın kendi rengi: açık zemin + koyu simge */
    .indigo .stat-icon {
        background: #eef2ff;
        color: #4f46e5;
    }

    .sky .stat-icon {
        background: #e0f2fe;
        color: #0284c7;
    }

    .amber .stat-icon {
        background: #fef3c7;
        color: #d97706;
    }

    .emerald .stat-icon {
        background: #d1fae5;
        color: #059669;
    }

    .stat-value {
        font-size: 1.75rem;
        font-weight: 700;
        line-height: 1.1;
    }

    .stat-label {
        color: var(--app-muted);
        font-size: 0.9rem;
    }

    /* ---- Alt bölüm: son fişler + hızlı işlemler */

    .grid {
        display: grid;
        grid-template-columns: minmax(0, 2fr) minmax(260px, 1fr);
        gap: 1.5rem;
        align-items: start;
    }

    @media (max-width: 1100px) {
        .grid {
            grid-template-columns: 1fr;
        }
    }

    .panel {
        background: var(--app-surface);
        border: 1px solid var(--app-border);
        border-radius: var(--app-radius);
        box-shadow: var(--app-shadow);
        overflow: hidden;
    }

    .panel-head {
        display: flex;
        justify-content: space-between;
        align-items: center;
        padding: 1rem 1.25rem;
        border-bottom: 1px solid var(--app-border);
    }

        .panel-head h2 {
            margin: 0;
            font-size: 1rem;
        }

    .link {
        color: var(--app-primary);
        text-decoration: none;
        font-weight: 600;
        font-size: 0.9rem;
    }

    /* Panelin içindeki tabloda ayrıca kart çerçevesi olmasın */
    .recent {
        border: none !important;
        border-radius: 0 !important;
        box-shadow: none !important;
    }

    .type {
        display: inline-flex;
        align-items: center;
        gap: 0.35rem;
        font-weight: 500;
    }

        .type.Sale {
            color: #059669;
        }

        .type.Purchase {
            color: #4f46e5;
        }

    .actions {
        display: flex;
        flex-direction: column;
        padding: 0.5rem;
    }

    .action {
        display: flex;
        align-items: center;
        gap: 0.875rem;
        padding: 0.875rem;
        border-radius: 10px;
        color: inherit;
        text-decoration: none;
        transition: background 0.15s;
    }

        .action:hover {
            background: #f8fafc;
        }

        .action strong {
            display: block;
        }

        .action small {
            color: var(--app-muted);
        }

    .action-icon {
        display: grid;
        place-items: center;
        width: 2.5rem;
        height: 2.5rem;
        flex-shrink: 0;
        border-radius: 10px;
        background: #eef2ff;
        color: #4f46e5;
    }

    .arrow {
        margin-left: auto;
        color: var(--app-muted);
    }
</style>