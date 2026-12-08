<script setup lang="ts">
    import type { DataTablePageEvent, DataTableSortEvent } from 'primevue/datatable'

    // Backend'deki StockDto'nun karşılığı
    interface Stock {
        id: string
        code: string
        name: string
        unit: string
        unitPrice: number
        balance: number
    }

    // Backend'deki PagedResult<T>'nin karşılığı
    interface PagedResult<T> {
        items: T[]
        totalCount: number
        pageNumber: number
        pageSize: number
    }

    const api = useApi()
    const { isAdmin, selectedCompanyId } = useAuth()

    // Tablonun durumu: hangi sayfa, kaç satır, arama ve sıralama
    const pageNumber = ref(1)
    const pageSize = ref(10)
    const search = ref('')
    const sortBy = ref<string>()
    const desc = ref(false)

    // Sayfa veya sıralama değişince liste backend'den yeniden istenir (watch)
    const { data: result, status, refresh } = await useAsyncData('stocks',
        () => api<PagedResult<Stock>>('/api/stocks', {
            query: {
                pageNumber: pageNumber.value,
                pageSize: pageSize.value,
                search: search.value || undefined,
                sortBy: sortBy.value,
                desc: desc.value
            }
        }),
        { watch: [pageNumber, pageSize, sortBy, desc] })

    function onPage(e: DataTablePageEvent) {
        pageNumber.value = e.page + 1 // PrimeVue sayfaları 0'dan sayar, backend 1'den
        pageSize.value = e.rows
    }

    function onSort(e: DataTableSortEvent) {
        sortBy.value = e.sortField as string
        desc.value = e.sortOrder === -1
    }

    // Arama her tuşta değil, Ara'ya basınca (veya Enter'da) yapılır
    function onSearch() {
        pageNumber.value = 1
        refresh()
    }

    const money = new Intl.NumberFormat('tr-TR', { style: 'currency', currency: 'TRY' })
    const number = new Intl.NumberFormat('tr-TR')

    // ---- Ekleme / düzenleme

    // Backend'deki StockRequest'in karşılığı
    interface StockForm {
        code: string
        name: string
        unit: string
        unitPrice: number | null
    }

    // Admin şirket seçmeden ekleme yapamaz: backend yeni kaydın şirketini X-Company-Id'den alır
    const canCreate = computed(() => !isAdmin.value || !!selectedCompanyId.value)

    const dialogVisible = ref(false)
    const editingId = ref<string | null>(null) // null: yeni kayıt, dolu: düzenlenen stoğun Id'si
    const form = reactive<StockForm>({ code: '', name: '', unit: '', unitPrice: null })
    const saving = ref(false)
    const formError = ref('')

    function openNew() {
        editingId.value = null
        Object.assign(form, { code: '', name: '', unit: '', unitPrice: null })
        formError.value = ''
        dialogVisible.value = true
    }

    function openEdit(stock: Stock) {
        editingId.value = stock.id
        Object.assign(form, { code: stock.code, name: stock.name, unit: stock.unit, unitPrice: stock.unitPrice })
        formError.value = ''
        dialogVisible.value = true
    }

    async function save() {
        saving.value = true
        formError.value = ''
        try {
            const body = { ...form, unitPrice: form.unitPrice ?? 0 }
            if (editingId.value)
                await api(`/api/stocks/${editingId.value}`, { method: 'PUT', body })
            else
                await api('/api/stocks', { method: 'POST', body })

            dialogVisible.value = false
            await refresh() // listeyi yeni haliyle tekrar getir
        } catch (e) {
            formError.value = apiErrorMessage(e) // pencere açık kalır, hata gösterilir
        } finally {
            saving.value = false
        }
    }

    // ---- Silme

    const deleting = ref<Stock | null>(null) // silinmek üzere onay bekleyen stok
    const deleteVisible = ref(false)
    const deleteBusy = ref(false)
    const deleteError = ref('')

    function askDelete(stock: Stock) {
        deleting.value = stock
        deleteError.value = ''
        deleteVisible.value = true
    }

    async function confirmDelete() {
        if (!deleting.value) return
        deleteBusy.value = true
        deleteError.value = ''
        try {
            await api(`/api/stocks/${deleting.value.id}`, { method: 'DELETE' })
            deleteVisible.value = false
            // Sayfadaki son kayıt silindiyse bir önceki sayfaya dön (watch listeyi yeniler)
            if (result.value?.items.length === 1 && pageNumber.value > 1)
                pageNumber.value--
            else
                await refresh()
        } catch (e) {
            deleteError.value = apiErrorMessage(e) // ör. "Bakiyesi sıfır olmayan stok silinemez."
        } finally {
            deleteBusy.value = false
        }
    }

    // ---- SysmondAX'e gönderim (yalnızca Admin)

    const sendVisible = ref(false)
    const sending = ref<Stock | null>(null)

    function askSend(stock: Stock) {
        sending.value = stock
        sendVisible.value = true
    }
</script>

<template>
    <div>
        <h1>Stoklar</h1>

        <div class="toolbar">
            <form class="search" @submit.prevent="onSearch">
                <InputText v-model="search" placeholder="Kod veya ad ara" />
                <Button type="submit" icon="pi pi-search" label="Ara" />
            </form>
            <Button label="Yeni stok" icon="pi pi-plus" :disabled="!canCreate" @click="openNew" />
        </div>
        <p v-if="!canCreate" class="hint">Stok eklemek için sağ üstten bir şirket seçin.</p>

        <DataTable :value="result?.items" data-key="id" lazy paginator striped-rows
                   :rows="pageSize" :first="(pageNumber - 1) * pageSize"
                   :total-records="result?.totalCount ?? 0"
                   :rows-per-page-options="[10, 20, 50]"
                   :loading="status === 'pending'"
                   @page="onPage" @sort="onSort">
            <template #empty>
                Kayıt bulunamadı.
            </template>

            <Column field="code" header="Kod" sortable />
            <Column field="name" header="Ad" sortable />
            <Column field="unit" header="Birim" />
            <Column field="unitPrice" header="Birim fiyat" sortable>
                <template #body="{ data: row }">
                    {{ money.format(row.unitPrice) }}
                </template>
            </Column>
            <Column field="balance" header="Bakiye" sortable>
                <template #body="{ data: row }">
                    {{ number.format(row.balance) }} {{ row.unit }}
                </template>
            </Column>
            <!--genişlik 10rem oldu, çöp kutusu butonu eklendi-->
            <Column style="width: 10rem">
                <template #body="{ data: row }">
                    <Button icon="pi pi-pencil" text rounded aria-label="Düzenle" @click="openEdit(row)" />
                    <Button icon="pi pi-trash" text rounded severity="danger" aria-label="Sil"
                            @click="askDelete(row)" />
                    <Button v-if="isAdmin" icon="pi pi-send" text rounded severity="info"
                            aria-label="SysmondAX'e gönder" @click="askSend(row)" />
                </template>
            </Column>
        </DataTable>

        <Dialog v-model:visible="dialogVisible" modal :header="editingId ? 'Stok düzenle' : 'Yeni stok'"
                :style="{ width: '28rem' }">
            <form class="form" @submit.prevent="save">
                <label for="code">Kod</label>
                <InputText id="code" v-model="form.code" fluid />

                <label for="name">Ad</label>
                <InputText id="name" v-model="form.name" fluid />

                <label for="unit">Birim</label>
                <InputText id="unit" v-model="form.unit" placeholder="kg, adet…" fluid />

                <label for="unitPrice">Birim fiyat</label>
                <InputNumber v-model="form.unitPrice" input-id="unitPrice" mode="currency" currency="TRY"
                             locale="tr-TR" :min="0" fluid />

                <Message v-if="formError" severity="error">{{ formError }}</Message>

                <div class="actions">
                    <Button type="button" label="Vazgeç" severity="secondary" text @click="dialogVisible = false" />
                    <Button type="submit" label="Kaydet" icon="pi pi-check" :loading="saving" />
                </div>
            </form>
        </Dialog>

        <Dialog v-model:visible="deleteVisible" modal header="Stok sil" :style="{ width: '26rem' }">
            <p>
                <b>{{ deleting?.code }} - {{ deleting?.name }}</b> stoğu silinsin mi?
            </p>

            <Message v-if="deleteError" severity="error">{{ deleteError }}</Message>

            <div class="actions">
                <Button label="Vazgeç" severity="secondary" text @click="deleteVisible = false" />
                <Button label="Sil" icon="pi pi-trash" severity="danger" :loading="deleteBusy"
                        @click="confirmDelete" />
            </div>
        </Dialog>

        <SysmondSendDialog v-model:visible="sendVisible" kind="stocks" :id="sending?.id ?? null"
                           :title="sending ? `${sending.code} - ${sending.name}` : ''" />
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