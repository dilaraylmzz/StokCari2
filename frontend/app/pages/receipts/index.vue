<script setup lang="ts">
    import type { DataTablePageEvent, DataTableSortEvent } from 'primevue/datatable'

    type ReceiptType = 'Sale' | 'Purchase'
    type ReceiptStatus = 'Draft' | 'Approved' | 'Cancelled'

    // Backend'deki ReceiptDto'nun karşılığı
    interface Receipt {
        id: string
        accountId: string
        accountName: string
        stockId: string
        stockName: string
        type: ReceiptType
        status: ReceiptStatus
        receiptSeriesId: string
        number: number | null
        docNo: string | null // onaylanınca dolar, ör. "ALS-6"
        receiptDate: string  // "2026-12-08" (backend DateOnly)
        quantity: number
        unitPrice: number
        totalAmount: number
        description: string | null
    }

    interface PagedResult<T> {
        items: T[]
        totalCount: number
        pageNumber: number
        pageSize: number
    }

    // Seçim listelerinde kullanılan cari/stok
    interface Option {
        id: string
        code: string
        name: string
        unitPrice?: number
        label: string // "KOD - Ad"
    }

    // Backend'deki ReceiptSeriesDto'nun karşılığı
    interface Series {
        id: string
        series: string
        type: ReceiptType
        lastNumber: number
    }

    const typeOptions = [
        { label: 'Alış (giriş)', value: 'Purchase' },
        { label: 'Satış (çıkış)', value: 'Sale' }
    ]
    const statusOptions = [
        { label: 'Taslak', value: 'Draft', severity: 'secondary' },
        { label: 'Onaylı', value: 'Approved', severity: 'success' },
        { label: 'İptal', value: 'Cancelled', severity: 'danger' }
    ]
    const typeLabel = (t: ReceiptType) => (t === 'Sale' ? 'Satış' : 'Alış')
    const statusOf = (s: ReceiptStatus) => statusOptions.find(o => o.value === s)!

    const api = useApi()
    const { isAdmin, selectedCompanyId } = useAuth()

    // ---- Liste

    const pageNumber = ref(1)
    const pageSize = ref(10)
    const search = ref('')
    const statusFilter = ref<ReceiptStatus | null>(null)
    const typeFilter = ref<ReceiptType | null>(null)
    const sortBy = ref<string>()
    const desc = ref(false)

    const { data: result, status, refresh } = await useAsyncData('receipts',
        () => api<PagedResult<Receipt>>('/api/receipts', {
            query: {
                pageNumber: pageNumber.value,
                pageSize: pageSize.value,
                search: search.value || undefined,
                status: statusFilter.value ?? undefined,
                type: typeFilter.value ?? undefined,
                sortBy: sortBy.value,
                desc: desc.value
            }
        }),
        { watch: [pageNumber, pageSize, sortBy, desc] })

    function onPage(e: DataTablePageEvent) {
        pageNumber.value = e.page + 1
        pageSize.value = e.rows
    }

    function onSort(e: DataTableSortEvent) {
        sortBy.value = e.sortField as string
        desc.value = e.sortOrder === -1
    }

    // Durum veya tür filtresi değişince 1. sayfadan tekrar ara
    watch([statusFilter, typeFilter], () => onSearch())

    function onSearch() {
        pageNumber.value = 1
        refresh()
    }

    const money = new Intl.NumberFormat('tr-TR', { style: 'currency', currency: 'TRY' })
    const number = new Intl.NumberFormat('tr-TR', { maximumFractionDigits: 3 })

    // ---- Tarih: backend "yyyy-MM-dd" bekler.
    // toISOString() UTC'ye çevirdiği için Türkiye saatinde tarihi bir gün geri kaydırabilir; bu yüzden elle biçimlendiriyoruz.
    function toDateOnly(d: Date) {
        const p = (n: number) => String(n).padStart(2, '0')
        return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}`
    }

    function fromDateOnly(s: string) {
        const [y, m, d] = s.split('-').map(Number) as [number, number, number]
        return new Date(y, m - 1, d)
    }

    const formatDate = (s: string) => fromDateOnly(s).toLocaleDateString('tr-TR')

    // ---- Ekleme / düzenleme

    interface ReceiptForm {
        type: ReceiptType
        receiptSeriesId: string | null
        receiptDate: Date | null
        accountId: string | null
        stockId: string | null
        quantity: number | null
        unitPrice: number | null
        description: string
    }

    const emptyForm = (): ReceiptForm => ({
        type: 'Purchase', receiptSeriesId: null, receiptDate: new Date(),
        accountId: null, stockId: null, quantity: null, unitPrice: null, description: ''
    })

    const canCreate = computed(() => !isAdmin.value || !!selectedCompanyId.value)

    const dialogVisible = ref(false)
    const editingId = ref<string | null>(null)
    const form = reactive<ReceiptForm>(emptyForm())
    const saving = ref(false)
    const formError = ref('')

    const accounts = ref<Option[]>([])
    const stocks = ref<Option[]>([])
    const series = ref<Series[]>([])

    // Formdaki anlık tutar (yalnızca gösterim; asıl tutarı backend hesaplar)
    const formTotal = computed(() => (form.quantity ?? 0) * (form.unitPrice ?? 0))

    // Cari ve stok seçim listeleri pencere açılırken yüklenir (ilk 100 kayıt)
    async function loadLookups() {
        const [a, s] = await Promise.all([
            api<PagedResult<Omit<Option, 'label'>>>('/api/accounts', { query: { pageSize: 100, sortBy: 'code' } }),
            api<PagedResult<Omit<Option, 'label'>>>('/api/stocks', { query: { pageSize: 100, sortBy: 'code' } })
        ])
        accounts.value = a.items.map(x => ({ ...x, label: `${x.code} - ${x.name}` }))
        stocks.value = s.items.map(x => ({ ...x, label: `${x.code} - ${x.name}` }))
    }

    // Seçili türe ait seriler; tek seri varsa otomatik seçilir
    async function loadSeries() {
        series.value = await api<Series[]>('/api/receipt-series', { query: { type: form.type } })
        if (!series.value.some(x => x.id === form.receiptSeriesId))
            form.receiptSeriesId = series.value.length === 1 ? series.value[0]!.id : null
    }

    async function onTypeChange() {
        try {
            await loadSeries()
        } catch (e) {
            formError.value = apiErrorMessage(e)
        }
    }

    // Stok seçilince, fiyat henüz girilmemişse stok kartındaki birim fiyat önerilir (elle girilen fiyat korunur)
    function onStockChange() {
        const s = stocks.value.find(x => x.id === form.stockId)
        if (s?.unitPrice && !form.unitPrice) form.unitPrice = s.unitPrice
    }

    async function openNew() {
        editingId.value = null
        Object.assign(form, emptyForm())
        formError.value = ''
        dialogVisible.value = true
        try {
            await Promise.all([loadLookups(), loadSeries()])
        } catch (e) {
            formError.value = apiErrorMessage(e)
        }
    }

    async function openEdit(r: Receipt) {
        editingId.value = r.id
        Object.assign(form, {
            type: r.type, receiptSeriesId: r.receiptSeriesId, receiptDate: fromDateOnly(r.receiptDate),
            accountId: r.accountId, stockId: r.stockId, quantity: r.quantity, unitPrice: r.unitPrice,
            description: r.description ?? ''
        })
        formError.value = ''
        dialogVisible.value = true
        try {
            await loadLookups() // tür ve seri düzenlenemediği için seri listesi gerekmez
        } catch (e) {
            formError.value = apiErrorMessage(e)
        }
    }

    async function save() {
        // Boş Guid backend'de anlaşılmaz bir hata verir; seçimleri burada kontrol ediyoruz
        if (!form.accountId || !form.stockId || !form.receiptDate || (!editingId.value && !form.receiptSeriesId)) {
            formError.value = 'Seri, tarih, cari ve stok seçilmelidir.'
            return
        }

        saving.value = true
        formError.value = ''
        try {
            const body = {
                accountId: form.accountId,
                stockId: form.stockId,
                receiptDate: toDateOnly(form.receiptDate),
                quantity: form.quantity ?? 0,
                unitPrice: form.unitPrice ?? 0,
                description: form.description.trim() || null
            }
            if (editingId.value)
                await api(`/api/receipts/${editingId.value}`, { method: 'PUT', body })
            else
                await api('/api/receipts', {
                    method: 'POST',
                    body: { ...body, type: form.type, receiptSeriesId: form.receiptSeriesId }
                })

            dialogVisible.value = false
            await refresh()
        } catch (e) {
            formError.value = apiErrorMessage(e)
        } finally {
            saving.value = false
        }
    }

    // ---- Onayla / iptal et / sil: tek bir onay penceresi, metni işleme göre değişir

    type ActionKind = 'approve' | 'cancel' | 'delete'

    const actionTexts = {
        approve: {
            header: 'Fiş onayla', label: 'Onayla', icon: 'pi pi-check', severity: 'success',
            question: 'onaylansın mı? Fiş numarası atanacak, stok ve cari bakiyeleri güncellenecek.'
        },
        cancel: {
            header: 'Fiş iptal', label: 'İptal et', icon: 'pi pi-ban', severity: 'warn',
            question: 'iptal edilsin mi? Bakiyeler geri alınacak; iptal edilen fiş tekrar açılamaz.'
        },
        delete: {
            header: 'Fiş sil', label: 'Sil', icon: 'pi pi-trash', severity: 'danger',
            question: 'silinsin mi?'
        }
    } as const

    const action = ref<{ kind: ActionKind; receipt: Receipt } | null>(null)
    const actionVisible = ref(false)
    const actionBusy = ref(false)
    const actionError = ref('')

    const receiptTitle = (r: Receipt) => `${r.docNo ?? 'Taslak fiş'} (${r.accountName})`

    function askAction(kind: ActionKind, receipt: Receipt) {
        action.value = { kind, receipt }
        actionError.value = ''
        actionVisible.value = true
    }

    async function confirmAction() {
        if (!action.value) return
        const { kind, receipt } = action.value
        actionBusy.value = true
        actionError.value = ''
        try {
            if (kind === 'delete')
                await api(`/api/receipts/${receipt.id}`, { method: 'DELETE' })
            else
                await api(`/api/receipts/${receipt.id}/${kind}`, { method: 'POST' }) // /approve veya /cancel

            actionVisible.value = false
            if (kind === 'delete' && result.value?.items.length === 1 && pageNumber.value > 1)
                pageNumber.value--
            else
                await refresh()
        } catch (e) {
            actionError.value = apiErrorMessage(e) // ör. "Stok yetersiz. Mevcut: 2, istenen: 5."
        } finally {
            actionBusy.value = false
        }
    }

    // ---- SysmondAX'e gönderim (yalnızca Admin, onaylı veya iptal edilmiş fiş)

    const sendVisible = ref(false)
    const sending = ref<Receipt | null>(null)

    function askSend(r: Receipt) {
        sending.value = r
        sendVisible.value = true
    }
</script>

<template>
    <div>
        <h1>Fişler</h1>

        <div class="toolbar">
            <form class="search" @submit.prevent="onSearch">
                <InputText v-model="search" placeholder="Ara" />
                <Select v-model="statusFilter" :options="statusOptions" option-label="label" option-value="value"
                        placeholder="Tüm durumlar" show-clear />
                <Select v-model="typeFilter" :options="typeOptions" option-label="label" option-value="value"
                        placeholder="Tüm türler" show-clear />
                <Button type="submit" icon="pi pi-search" label="Ara" />
            </form>
            <Button label="Yeni fiş" icon="pi pi-plus" :disabled="!canCreate" @click="openNew" />
        </div>
        <p v-if="!canCreate" class="hint">Fiş eklemek için sağ üstten bir şirket seçin.</p>

        <DataTable :value="result?.items" data-key="id" lazy paginator striped-rows
                   :rows="pageSize" :first="(pageNumber - 1) * pageSize"
                   :total-records="result?.totalCount ?? 0"
                   :rows-per-page-options="[10, 20, 50]"
                   :loading="status === 'pending'"
                   @page="onPage" @sort="onSort">
            <template #empty>
                Kayıt bulunamadı.
            </template>

            <!-- sort-field: backend'in beklediği SortBy değeri (date, number, total) -->
            <Column field="docNo" header="Belge no" sortable sort-field="number">
                <template #body="{ data: row }">
                    {{ row.docNo ?? '—' }}
                </template>
            </Column>
            <Column field="receiptDate" header="Tarih" sortable sort-field="date">
                <template #body="{ data: row }">
                    {{ formatDate(row.receiptDate) }}
                </template>
            </Column>
            <Column field="type" header="Tür">
                <template #body="{ data: row }">
                    {{ typeLabel(row.type) }}
                </template>
            </Column>
            <Column field="accountName" header="Cari" />
            <Column field="stockName" header="Stok" />
            <Column field="quantity" header="Miktar">
                <template #body="{ data: row }">
                    {{ number.format(row.quantity) }}
                </template>
            </Column>
            <Column field="totalAmount" header="Tutar" sortable sort-field="total">
                <template #body="{ data: row }">
                    {{ money.format(row.totalAmount) }}
                </template>
            </Column>
            <Column field="status" header="Durum">
                <template #body="{ data: row }">
                    <Tag :value="statusOf(row.status).label" :severity="statusOf(row.status).severity" />
                </template>
            </Column>
            <Column style="width: 10rem">
                <template #body="{ data: row }">
                    <template v-if="row.status === 'Draft'">
                        <Button icon="pi pi-pencil" text rounded aria-label="Düzenle" @click="openEdit(row)" />
                        <Button icon="pi pi-check" text rounded severity="success" aria-label="Onayla"
                                @click="askAction('approve', row)" />
                        <Button icon="pi pi-trash" text rounded severity="danger" aria-label="Sil"
                                @click="askAction('delete', row)" />
                    </template>
                    <template v-else-if="row.status === 'Approved'">
                        <Button icon="pi pi-ban" text rounded severity="warn"
                                aria-label="İptal et" @click="askAction('cancel', row)" />
                        <Button v-if="isAdmin" icon="pi pi-send" text rounded severity="info"
                                aria-label="SysmondAX'e gönder" @click="askSend(row)" />
                    </template>
                    <Button v-else-if="row.status === 'Cancelled' && isAdmin" icon="pi pi-replay" text rounded
                            severity="info" aria-label="İptali SysmondAX'e gönder" @click="askSend(row)" />
                </template>
            </Column>
        </DataTable>

        <!-- Ekleme / düzenleme penceresi -->
        <Dialog v-model:visible="dialogVisible" modal :header="editingId ? 'Fiş düzenle' : 'Yeni fiş'"
                :style="{ width: '32rem' }">
            <form class="form" @submit.prevent="save">
                <template v-if="!editingId">
                    <label for="type">Tür</label>
                    <Select v-model="form.type" input-id="type" :options="typeOptions"
                            option-label="label" option-value="value" fluid @change="onTypeChange" />

                    <label for="series">Seri</label>
                    <Select v-model="form.receiptSeriesId" input-id="series" :options="series"
                            option-label="series" option-value="id" placeholder="Seri seçin" fluid />
                    <small v-if="!series.length" class="hint">Bu tür için tanımlı seri yok; Admin'in seri eklemesi gerekir.</small>
                </template>
                <p v-else class="info">Tür: {{ typeLabel(form.type) }} (tür ve seri değiştirilemez)</p>

                <label for="date">Tarih</label>
                <DatePicker v-model="form.receiptDate" input-id="date" date-format="dd.mm.yy" show-icon fluid />

                <label for="account">Cari</label>
                <Select v-model="form.accountId" input-id="account" :options="accounts" option-label="label"
                        option-value="id" filter placeholder="Cari seçin" fluid />

                <label for="stock">Stok</label>
                <Select v-model="form.stockId" input-id="stock" :options="stocks" option-label="label"
                        option-value="id" filter placeholder="Stok seçin" fluid @change="onStockChange" />

                <label for="quantity">Miktar</label>
                <InputNumber v-model="form.quantity" input-id="quantity" :min="0" :max-fraction-digits="3"
                             locale="tr-TR" fluid />

                <label for="unitPrice">Birim fiyat</label>
                <InputNumber v-model="form.unitPrice" input-id="unitPrice" mode="currency" currency="TRY"
                             locale="tr-TR" :min="0" fluid />

                <label for="description">Açıklama</label>
                <Textarea id="description" v-model="form.description" rows="2" auto-resize fluid />

                <p class="info">Tutar: <b>{{ money.format(formTotal) }}</b></p>

                <Message v-if="formError" severity="error">{{ formError }}</Message>

                <div class="actions">
                    <Button type="button" label="Vazgeç" severity="secondary" text @click="dialogVisible = false" />
                    <Button type="submit" label="Kaydet" icon="pi pi-check" :loading="saving" />
                </div>
            </form>
        </Dialog>

        <!-- Onayla / iptal / sil penceresi -->
        <Dialog v-model:visible="actionVisible" modal :header="action ? actionTexts[action.kind].header : ''"
                :style="{ width: '28rem' }">
            <p v-if="action">
                <b>{{ receiptTitle(action.receipt) }}</b> {{ actionTexts[action.kind].question }}
            </p>

            <Message v-if="actionError" severity="error">{{ actionError }}</Message>

            <div v-if="action" class="actions">
                <Button label="Vazgeç" severity="secondary" text @click="actionVisible = false" />
                <Button :label="actionTexts[action.kind].label" :icon="actionTexts[action.kind].icon"
                        :severity="actionTexts[action.kind].severity" :loading="actionBusy"
                        @click="confirmAction" />
            </div>
        </Dialog>

        <SysmondSendDialog v-model:visible="sendVisible" kind="receipts" :id="sending?.id ?? null"
                           :title="sending ? receiptTitle(sending) : ''" 
                           :undo="sending?.status === 'Cancelled'"/>
    </div>
</template>

<style scoped>
    .toolbar {
        display: flex;
        justify-content: space-between;
        gap: 0.5rem;
        margin-bottom: 0.5rem;
    }

    .search {
        display: flex;
        gap: 0.5rem;
    }

    .hint {
        color: #64748b;
        font-size: 0.9rem;
        margin: 0 0 1rem;
    }

    .info {
        margin: 0.25rem 0;
        color: #475569;
    }

    .form {
        display: flex;
        flex-direction: column;
        gap: 0.5rem;
    }

    .actions {
        display: flex;
        justify-content: flex-end;
        gap: 0.5rem;
        margin-top: 0.5rem;
    }
</style>