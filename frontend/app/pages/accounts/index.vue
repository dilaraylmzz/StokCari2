<script setup lang="ts">
    import type { DataTablePageEvent, DataTableSortEvent } from 'primevue/datatable'

    type AccountType = 'Customer' | 'Supplier'

    // Backend'deki AccountDto'nun karşılığı
    interface Account {
        id: string
        code: string
        name: string
        type: AccountType
        taxNumber: string | null
        phone: string | null
        email: string | null
        address: string | null
        balance: number
    }

    interface PagedResult<T> {
        items: T[]
        totalCount: number
        pageNumber: number
        pageSize: number
    }

    // Tür seçenekleri: backend enum'u metin olarak bekler/döndürür (Customer, Supplier)
    const typeOptions = [
        { label: 'Müşteri', value: 'Customer' },
        { label: 'Tedarikçi', value: 'Supplier' }
    ]
    const typeLabel = (t: AccountType) => typeOptions.find(o => o.value === t)?.label ?? t

    const api = useApi()
    const { isAdmin, selectedCompanyId } = useAuth()

    // Tablonun durumu
    const pageNumber = ref(1)
    const pageSize = ref(10)
    const search = ref('')
    const typeFilter = ref<AccountType | null>(null)
    const sortBy = ref<string>()
    const desc = ref(false)

    const { data: result, status, refresh } = await useAsyncData('accounts',
        () => api<PagedResult<Account>>('/api/accounts', {
            query: {
                pageNumber: pageNumber.value,
                pageSize: pageSize.value,
                search: search.value || undefined,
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

    // Tür filtresi değişince 1. sayfadan tekrar ara
    watch(typeFilter, () => onSearch())

    function onSearch() {
        pageNumber.value = 1
        refresh()
    }

    const money = new Intl.NumberFormat('tr-TR', { style: 'currency', currency: 'TRY' })

    // Bakiye: + borç (B), - alacak (A)
    function formatBalance(b: number) {
        if (b === 0) return money.format(0)
        return `${money.format(Math.abs(b))} ${b > 0 ? 'B' : 'A'}`
    }

    // ---- Ekleme / düzenleme

    // Backend'deki AccountRequest'in karşılığı
    interface AccountForm {
        code: string
        name: string
        type: AccountType
        taxNumber: string
        phone: string
        email: string
        address: string
    }

    const canCreate = computed(() => !isAdmin.value || !!selectedCompanyId.value)

    const emptyForm = (): AccountForm =>
        ({ code: '', name: '', type: 'Customer', taxNumber: '', phone: '', email: '', address: '' })

    const dialogVisible = ref(false)
    const editingId = ref<string | null>(null)
    const form = reactive<AccountForm>(emptyForm())
    const saving = ref(false)
    const formError = ref('')

    function openNew() {
        editingId.value = null
        Object.assign(form, emptyForm())
        formError.value = ''
        dialogVisible.value = true
    }

    function openEdit(a: Account) {
        editingId.value = a.id
        Object.assign(form, {
            code: a.code, name: a.name, type: a.type,
            taxNumber: a.taxNumber ?? '', phone: a.phone ?? '', email: a.email ?? '', address: a.address ?? ''
        })
        formError.value = ''
        dialogVisible.value = true
    }

    async function save() {
        saving.value = true
        formError.value = ''
        try {
            // Boş bırakılan isteğe bağlı alanlar null gönderilir (boş e-posta "geçersiz" sayılmasın)
            const body = {
                ...form,
                taxNumber: form.taxNumber.trim() || null,
                phone: form.phone.trim() || null,
                email: form.email.trim() || null,
                address: form.address.trim() || null
            }
            if (editingId.value)
                await api(`/api/accounts/${editingId.value}`, { method: 'PUT', body })
            else
                await api('/api/accounts', { method: 'POST', body })

            dialogVisible.value = false
            await refresh()
        } catch (e) {
            formError.value = apiErrorMessage(e)
        } finally {
            saving.value = false
        }
    }

    // ---- Silme

    const deleting = ref<Account | null>(null)
    const deleteVisible = ref(false)
    const deleteBusy = ref(false)
    const deleteError = ref('')

    function askDelete(a: Account) {
        deleting.value = a
        deleteError.value = ''
        deleteVisible.value = true
    }

    async function confirmDelete() {
        if (!deleting.value) return
        deleteBusy.value = true
        deleteError.value = ''
        try {
            await api(`/api/accounts/${deleting.value.id}`, { method: 'DELETE' })
            deleteVisible.value = false
            if (result.value?.items.length === 1 && pageNumber.value > 1)
                pageNumber.value--
            else
                await refresh()
        } catch (e) {
            deleteError.value = apiErrorMessage(e)
        } finally {
            deleteBusy.value = false
        }
    }

    // ---- SysmondAX'e gönderim (yalnızca Admin)

    const sendVisible = ref(false)
    const sending = ref<Account | null>(null)

    function askSend(a: Account) {
        sending.value = a
        sendVisible.value = true
    }
</script>

<template>
    <div>
        <h1>Cariler</h1>

        <div class="toolbar">
            <form class="search" @submit.prevent="onSearch">
                <InputText v-model="search" placeholder="Kod veya ad ara" />
                <Select v-model="typeFilter" :options="typeOptions" option-label="label" option-value="value"
                        placeholder="Tüm türler" show-clear />
                <Button type="submit" icon="pi pi-search" label="Ara" />
            </form>
            <Button label="Yeni cari" icon="pi pi-plus" :disabled="!canCreate" @click="openNew" />
        </div>
        <p v-if="!canCreate" class="hint">Cari eklemek için sağ üstten bir şirket seçin.</p>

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
            <Column field="type" header="Tür">
                <template #body="{ data: row }">
                    {{ typeLabel(row.type) }}
                </template>
            </Column>
            <Column field="phone" header="Telefon" />
            <Column field="balance" header="Bakiye" sortable>
                <template #body="{ data: row }">
                    {{ formatBalance(row.balance) }}
                </template>
            </Column>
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

        <Dialog v-model:visible="dialogVisible" modal :header="editingId ? 'Cari düzenle' : 'Yeni cari'"
                :style="{ width: '30rem' }">
            <form class="form" @submit.prevent="save">
                <label for="code">Kod</label>
                <InputText id="code" v-model="form.code" fluid />

                <label for="name">Ad / Unvan</label>
                <InputText id="name" v-model="form.name" fluid />

                <label for="type">Tür</label>
                <Select v-model="form.type" input-id="type" :options="typeOptions"
                        option-label="label" option-value="value" fluid />

                <label for="taxNumber">Vergi no / TCKN</label>
                <InputText id="taxNumber" v-model="form.taxNumber" fluid />

                <label for="phone">Telefon</label>
                <InputText id="phone" v-model="form.phone" fluid />

                <label for="email">E-posta</label>
                <InputText id="email" v-model="form.email" type="email" fluid />

                <label for="address">Adres</label>
                <Textarea id="address" v-model="form.address" rows="2" auto-resize fluid />

                <Message v-if="formError" severity="error">{{ formError }}</Message>

                <div class="actions">
                    <Button type="button" label="Vazgeç" severity="secondary" text @click="dialogVisible = false" />
                    <Button type="submit" label="Kaydet" icon="pi pi-check" :loading="saving" />
                </div>
            </form>
        </Dialog>

        <Dialog v-model:visible="deleteVisible" modal header="Cari sil" :style="{ width: '26rem' }">
            <p>
                <b>{{ deleting?.code }} - {{ deleting?.name }}</b> carisi silinsin mi?
            </p>

            <Message v-if="deleteError" severity="error">{{ deleteError }}</Message>

            <div class="actions">
                <Button label="Vazgeç" severity="secondary" text @click="deleteVisible = false" />
                <Button label="Sil" icon="pi pi-trash" severity="danger" :loading="deleteBusy"
                        @click="confirmDelete" />
            </div>
        </Dialog>

        <SysmondSendDialog v-model:visible="sendVisible" kind="accounts" :id="sending?.id ?? null"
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