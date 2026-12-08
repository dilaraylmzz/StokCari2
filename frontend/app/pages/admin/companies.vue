<script setup lang="ts">
    import type { DataTablePageEvent, DataTableSortEvent } from 'primevue/datatable'

    definePageMeta({ middleware: 'admin' })

    // Backend'deki CompanyDto'nun karşılığı
    interface Company {
        id: string
        code: string
        name: string
        taxNumber: string | null
        isActive: boolean
    }

    interface PagedResult<T> {
        items: T[]
        totalCount: number
        pageNumber: number
        pageSize: number
    }

    // Sağ üstte seçili şirket olsa bile tüm şirketler görünmeli: X-Company-Id gönderilmez
    const api = useApi({ withCompany: false })

    // ---- Liste

    const pageNumber = ref(1)
    const pageSize = ref(10)
    const search = ref('')
    const sortBy = ref<string>()
    const desc = ref(false)

    const { data: result, status, refresh } = await useAsyncData('admin-companies',
        () => api<PagedResult<Company>>('/api/companies', {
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
        pageNumber.value = e.page + 1
        pageSize.value = e.rows
    }

    function onSort(e: DataTableSortEvent) {
        sortBy.value = e.sortField as string
        desc.value = e.sortOrder === -1
    }

    function onSearch() {
        pageNumber.value = 1
        refresh()
    }

    // Liste değişince sağ üstteki şirket seçicisi de güncellensin
    async function refreshAll() {
        await Promise.all([refresh(), refreshNuxtData('layout-companies')])
    }

    // ---- Ekleme / düzenleme

    // Backend'deki CompanyRequest'in karşılığı
    interface CompanyForm {
        code: string
        name: string
        taxNumber: string
        isActive: boolean
    }

    const emptyForm = (): CompanyForm => ({ code: '', name: '', taxNumber: '', isActive: true })

    const dialogVisible = ref(false)
    const editingId = ref<string | null>(null)
    const form = reactive<CompanyForm>(emptyForm())
    const saving = ref(false)
    const formError = ref('')

    function openNew() {
        editingId.value = null
        Object.assign(form, emptyForm())
        formError.value = ''
        dialogVisible.value = true
    }

    function openEdit(c: Company) {
        editingId.value = c.id
        Object.assign(form, { code: c.code, name: c.name, taxNumber: c.taxNumber ?? '', isActive: c.isActive })
        formError.value = ''
        dialogVisible.value = true
    }

    async function save() {
        saving.value = true
        formError.value = ''
        try {
            const body = { ...form, taxNumber: form.taxNumber.trim() || null }
            if (editingId.value)
                await api(`/api/companies/${editingId.value}`, { method: 'PUT', body })
            else
                await api('/api/companies', { method: 'POST', body })

            dialogVisible.value = false
            await refreshAll()
        } catch (e) {
            formError.value = apiErrorMessage(e)
        } finally {
            saving.value = false
        }
    }

    // ---- Silme

    const deleting = ref<Company | null>(null)
    const deleteVisible = ref(false)
    const deleteBusy = ref(false)
    const deleteError = ref('')

    function askDelete(c: Company) {
        deleting.value = c
        deleteError.value = ''
        deleteVisible.value = true
    }

    async function confirmDelete() {
        if (!deleting.value) return
        deleteBusy.value = true
        deleteError.value = ''
        try {
            await api(`/api/companies/${deleting.value.id}`, { method: 'DELETE' })
            deleteVisible.value = false
            if (result.value?.items.length === 1 && pageNumber.value > 1)
                pageNumber.value--
            await refreshAll()
        } catch (e) {
            deleteError.value = apiErrorMessage(e) // ör. "Aktif kullanıcısı olan şirket silinemez."
        } finally {
            deleteBusy.value = false
        }
    }
</script>

<template>
    <div>
        <h1>Şirketler</h1>

        <div class="toolbar">
            <form class="search" @submit.prevent="onSearch">
                <InputText v-model="search" placeholder="Kod veya ad ara" />
                <Button type="submit" icon="pi pi-search" label="Ara" />
            </form>
            <Button label="Yeni şirket" icon="pi pi-plus" @click="openNew" />
        </div>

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
            <Column field="taxNumber" header="Vergi no" />
            <Column field="isActive" header="Durum">
                <template #body="{ data: row }">
                    <Tag :value="row.isActive ? 'Aktif' : 'Pasif'" :severity="row.isActive ? 'success' : 'secondary'" />
                </template>
            </Column>
            <Column style="width: 7rem">
                <template #body="{ data: row }">
                    <Button icon="pi pi-pencil" text rounded aria-label="Düzenle" @click="openEdit(row)" />
                    <Button icon="pi pi-trash" text rounded severity="danger" aria-label="Sil"
                            @click="askDelete(row)" />
                </template>
            </Column>
        </DataTable>

        <Dialog v-model:visible="dialogVisible" modal :header="editingId ? 'Şirket düzenle' : 'Yeni şirket'"
                :style="{ width: '28rem' }">
            <form class="form" @submit.prevent="save">
                <label for="code">Kod</label>
                <InputText id="code" v-model="form.code" fluid />

                <label for="name">Ad / Unvan</label>
                <InputText id="name" v-model="form.name" fluid />

                <label for="taxNumber">Vergi no</label>
                <InputText id="taxNumber" v-model="form.taxNumber" fluid />

                <div class="switch">
                    <ToggleSwitch v-model="form.isActive" input-id="isActive" />
                    <label for="isActive">Aktif</label>
                </div>
                <small v-if="!form.isActive" class="hint">Pasif şirketin kullanıcıları giriş yapamaz ve şirket, seçicide görünmez.</small>

                <Message v-if="formError" severity="error">{{ formError }}</Message>

                <div class="actions">
                    <Button type="button" label="Vazgeç" severity="secondary" text @click="dialogVisible = false" />
                    <Button type="submit" label="Kaydet" icon="pi pi-check" :loading="saving" />
                </div>
            </form>
        </Dialog>

        <Dialog v-model:visible="deleteVisible" modal header="Şirket sil" :style="{ width: '26rem' }">
            <p>
                <b>{{ deleting?.code }} - {{ deleting?.name }}</b> şirketi silinsin mi?
            </p>

            <Message v-if="deleteError" severity="error">{{ deleteError }}</Message>

            <div class="actions">
                <Button label="Vazgeç" severity="secondary" text @click="deleteVisible = false" />
                <Button label="Sil" icon="pi pi-trash" severity="danger" :loading="deleteBusy"
                        @click="confirmDelete" />
            </div>
        </Dialog>
    </div>
</template>

<style scoped>
    .toolbar {
        display: flex;
        justify-content: space-between;
        gap: 0.5rem;
        margin-bottom: 1rem;
    }

    .search {
        display: flex;
        gap: 0.5rem;
    }

    .hint {
        color: #64748b;
        font-size: 0.9rem;
    }

    .form {
        display: flex;
        flex-direction: column;
        gap: 0.5rem;
    }

    .switch {
        display: flex;
        align-items: center;
        gap: 0.5rem;
        margin-top: 0.25rem;
    }

    .actions {
        display: flex;
        justify-content: flex-end;
        gap: 0.5rem;
        margin-top: 0.5rem;
    }
</style>