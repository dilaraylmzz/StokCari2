<script setup lang="ts">
    import type { DataTablePageEvent, DataTableSortEvent } from 'primevue/datatable'

    definePageMeta({ middleware: 'admin' })

    type UserRole = 'Admin' | 'User'

    // Backend'deki UserDto'nun karşılığı
    interface User {
        id: string
        companyId: string | null
        username: string
        email: string
        role: UserRole
        isActive: boolean
    }

    interface Company {
        id: string
        name: string
        isActive: boolean
    }

    interface PagedResult<T> {
        items: T[]
        totalCount: number
        pageNumber: number
        pageSize: number
    }

    const roleOptions = [
        { label: 'Admin', value: 'Admin' },
        { label: 'Kullanıcı', value: 'User' }
    ]
    const roleLabel = (r: UserRole) => (r === 'Admin' ? 'Admin' : 'Kullanıcı')

    // Admin kullanıcılar şirketsiz olduğu için X-Company-Id gönderilirse listede görünmezler
    const api = useApi({ withCompany: false })
    const { user: me } = useAuth()

    // Kendi hesabı: silinemez, rolü ve aktifliği değiştirilemez (yanlışlıkla kendini kilitlememek için)
    const isMe = (u: User) => u.id === me.value?.userId

    // ---- Şirketler: tabloda ad göstermek ve formda seçmek için

    const { data: companies } = await useAsyncData('admin-users-companies',
        () => api<PagedResult<Company>>('/api/companies', { query: { pageSize: 100, sortBy: 'name' } }))

    const companyName = (id: string | null) =>
        id ? (companies.value?.items.find(c => c.id === id)?.name ?? '?') : '—'

    // Formda pasif şirketler "(pasif)" ekiyle gösterilir
    const companyOptions = computed(() =>
        (companies.value?.items ?? []).map(c => ({ id: c.id, label: c.isActive ? c.name : `${c.name} (pasif)` })))

    // ---- Liste

    const pageNumber = ref(1)
    const pageSize = ref(10)
    const search = ref('')
    const roleFilter = ref<UserRole | null>(null)
    const sortBy = ref<string>()
    const desc = ref(false)

    const { data: result, status, refresh } = await useAsyncData('admin-users',
        () => api<PagedResult<User>>('/api/users', {
            query: {
                pageNumber: pageNumber.value,
                pageSize: pageSize.value,
                search: search.value || undefined,
                role: roleFilter.value ?? undefined,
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

    watch(roleFilter, () => onSearch())

    function onSearch() {
        pageNumber.value = 1
        refresh()
    }

    // ---- Ekleme / düzenleme

    interface UserForm {
        username: string
        email: string
        password: string // yeni kullanıcıda parola, düzenlemede "yeni parola" (boşsa değişmez)
        role: UserRole
        companyId: string | null
        isActive: boolean
    }

    const emptyForm = (): UserForm =>
        ({ username: '', email: '', password: '', role: 'User', companyId: null, isActive: true })

    const dialogVisible = ref(false)
    const editing = ref<User | null>(null) // null: yeni kullanıcı
    const form = reactive<UserForm>(emptyForm())
    const saving = ref(false)
    const formError = ref('')

    function openNew() {
        editing.value = null
        Object.assign(form, emptyForm())
        formError.value = ''
        dialogVisible.value = true
    }

    function openEdit(u: User) {
        editing.value = u
        Object.assign(form, {
            username: u.username, email: u.email, password: '',
            role: u.role, companyId: u.companyId, isActive: u.isActive
        })
        formError.value = ''
        dialogVisible.value = true
    }

    async function save() {
        if (form.role === 'User' && !form.companyId) {
            formError.value = 'Kullanıcı rolü için şirket seçilmelidir.'
            return
        }

        saving.value = true
        formError.value = ''
        try {
            // Admin şirkete bağlanamaz: rol Admin ise şirket boş gönderilir
            const companyId = form.role === 'Admin' ? null : form.companyId

            if (editing.value)
                await api(`/api/users/${editing.value.id}`, {
                    method: 'PUT',
                    body: {
                        email: form.email.trim(),
                        role: form.role,
                        companyId,
                        isActive: form.isActive,
                        newPassword: form.password || null
                    }
                })
            else
                await api('/api/users', {
                    method: 'POST',
                    body: {
                        username: form.username.trim(),
                        email: form.email.trim(),
                        password: form.password,
                        role: form.role,
                        companyId
                    }
                })

            dialogVisible.value = false
            await refresh()
        } catch (e) {
            formError.value = apiErrorMessage(e)
        } finally {
            saving.value = false
        }
    }

    // ---- Silme

    const deleting = ref<User | null>(null)
    const deleteVisible = ref(false)
    const deleteBusy = ref(false)
    const deleteError = ref('')

    function askDelete(u: User) {
        deleting.value = u
        deleteError.value = ''
        deleteVisible.value = true
    }

    async function confirmDelete() {
        if (!deleting.value) return
        deleteBusy.value = true
        deleteError.value = ''
        try {
            await api(`/api/users/${deleting.value.id}`, { method: 'DELETE' })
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
</script>

<template>
    <div>
        <h1>Kullanıcılar</h1>

        <div class="toolbar">
            <form class="search" @submit.prevent="onSearch">
                <InputText v-model="search" placeholder="Kullanıcı adı veya e-posta" />
                <Select v-model="roleFilter" :options="roleOptions" option-label="label" option-value="value"
                        placeholder="Tüm roller" show-clear />
                <Button type="submit" icon="pi pi-search" label="Ara" />
            </form>
            <Button label="Yeni kullanıcı" icon="pi pi-plus" @click="openNew" />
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

            <Column field="username" header="Kullanıcı adı" sortable>
                <template #body="{ data: row }">
                    {{ row.username }}
                    <Tag v-if="isMe(row)" value="Siz" severity="info" class="me" />
                </template>
            </Column>
            <Column field="email" header="E-posta" sortable />
            <Column field="role" header="Rol">
                <template #body="{ data: row }">
                    {{ roleLabel(row.role) }}
                </template>
            </Column>
            <Column field="companyId" header="Şirket">
                <template #body="{ data: row }">
                    {{ companyName(row.companyId) }}
                </template>
            </Column>
            <Column field="isActive" header="Durum">
                <template #body="{ data: row }">
                    <Tag :value="row.isActive ? 'Aktif' : 'Pasif'" :severity="row.isActive ? 'success' : 'secondary'" />
                </template>
            </Column>
            <Column style="width: 7rem">
                <template #body="{ data: row }">
                    <Button icon="pi pi-pencil" text rounded aria-label="Düzenle" @click="openEdit(row)" />
                    <Button v-if="!isMe(row)" icon="pi pi-trash" text rounded severity="danger" aria-label="Sil"
                            @click="askDelete(row)" />
                </template>
            </Column>
        </DataTable>

        <Dialog v-model:visible="dialogVisible" modal :header="editing ? 'Kullanıcı düzenle' : 'Yeni kullanıcı'"
                :style="{ width: '28rem' }">
            <form class="form" @submit.prevent="save">
                <label for="username">Kullanıcı adı</label>
                <InputText id="username" v-model="form.username" :disabled="!!editing" fluid />
                <small v-if="editing" class="hint">Kullanıcı adı değiştirilemez.</small>

                <label for="email">E-posta</label>
                <InputText id="email" v-model="form.email" type="email" fluid />

                <label for="password">{{ editing ? 'Yeni parola' : 'Parola' }}</label>
                <Password v-model="form.password" input-id="password" :feedback="false" toggle-mask fluid
                          :placeholder="editing ? 'Değişmeyecekse boş bırakın' : 'En az 8 karakter'" />

                <label for="role">Rol</label>
                <Select v-model="form.role" input-id="role" :options="roleOptions" option-label="label"
                        option-value="value" :disabled="!!editing && isMe(editing)" fluid />

                <template v-if="form.role === 'User'">
                    <label for="company">Şirket</label>
                    <Select v-model="form.companyId" input-id="company" :options="companyOptions"
                            option-label="label" option-value="id" placeholder="Şirket seçin" fluid />
                </template>

                <div v-if="editing" class="switch">
                    <ToggleSwitch v-model="form.isActive" input-id="isActive" :disabled="isMe(editing)" />
                    <label for="isActive">Aktif</label>
                </div>
                <small v-if="editing && isMe(editing)" class="hint">Kendi hesabınızın rolünü ve aktifliğini değiştiremezsiniz.</small>

                <Message v-if="formError" severity="error">{{ formError }}</Message>

                <div class="actions">
                    <Button type="button" label="Vazgeç" severity="secondary" text @click="dialogVisible = false" />
                    <Button type="submit" label="Kaydet" icon="pi pi-check" :loading="saving" />
                </div>
            </form>
        </Dialog>

        <Dialog v-model:visible="deleteVisible" modal header="Kullanıcı sil" :style="{ width: '26rem' }">
            <p>
                <b>{{ deleting?.username }}</b> kullanıcısı silinsin mi? Bu kullanıcı artık giriş yapamaz.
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

    .me {
        margin-left: 0.5rem;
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