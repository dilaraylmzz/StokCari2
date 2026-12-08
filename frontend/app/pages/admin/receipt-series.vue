<script setup lang="ts">
    definePageMeta({ middleware: 'admin' })

    type ReceiptType = 'Sale' | 'Purchase'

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
    const typeLabel = (t: ReceiptType) => (t === 'Sale' ? 'Satış' : 'Alış')

    // Seriler şirkete özel: X-Company-Id gönderilir (varsayılan)
    const api = useApi()
    const { selectedCompanyId } = useAuth()

    // Şirket seçili değilse backend "şirket seçilmelidir" der; istek hiç atılmaz.
    // Şirket değişince layout'taki refreshNuxtData() bu listeyi de yeniler.
    const { data: series, status, refresh } = await useAsyncData('admin-receipt-series',
        () => selectedCompanyId.value
            ? api<Series[]>('/api/receipt-series')
            : Promise.resolve([] as Series[]))

    // ---- Ekleme

    const dialogVisible = ref(false)
    const form = reactive<{ series: string; type: ReceiptType }>({ series: '', type: 'Sale' })
    const saving = ref(false)
    const formError = ref('')

    function openNew() {
        Object.assign(form, { series: '', type: 'Sale' })
        formError.value = ''
        dialogVisible.value = true
    }

    async function save() {
        saving.value = true
        formError.value = ''
        try {
            await api('/api/receipt-series', {
                method: 'POST',
                body: { series: form.series.trim(), type: form.type }
            })
            dialogVisible.value = false
            await refresh()
        } catch (e) {
            formError.value = apiErrorMessage(e) // ör. "'STS' serisi bu şirkette zaten tanımlı."
        } finally {
            saving.value = false
        }
    }
</script>

<template>
    <div>
        <h1>Fiş serileri</h1>

        <template v-if="selectedCompanyId">
            <div class="toolbar">
                <span class="hint">Seriler seçili şirkete aittir. Seri onaylanan her fişte bir numara ilerler.</span>
                <Button label="Yeni seri" icon="pi pi-plus" @click="openNew" />
            </div>

            <DataTable :value="series ?? []" data-key="id" striped-rows :loading="status === 'pending'">
                <template #empty>
                    Bu şirket için tanımlı seri yok.
                </template>

                <Column field="series" header="Seri" />
                <Column field="type" header="Tür">
                    <template #body="{ data: row }">
                        {{ typeLabel(row.type) }}
                    </template>
                </Column>
                <Column field="lastNumber" header="Son numara" />
                <Column header="Sonraki belge no">
                    <template #body="{ data: row }">
                        {{ row.series }}-{{ row.lastNumber + 1 }}
                    </template>
                </Column>
            </DataTable>
        </template>
        <Message v-else severity="info">Serileri görmek ve eklemek için sağ üstten bir şirket seçin.</Message>

        <Dialog v-model:visible="dialogVisible" modal header="Yeni seri" :style="{ width: '24rem' }">
            <form class="form" @submit.prevent="save">
                <label for="series">Seri adı</label>
                <InputText id="series" v-model="form.series" placeholder="ör. STS" maxlength="10" fluid />
                <small class="hint">Yalnızca harf ve rakam; büyük harfe çevrilir.</small>

                <label for="type">Tür</label>
                <Select v-model="form.type" input-id="type" :options="typeOptions"
                        option-label="label" option-value="value" fluid />

                <Message v-if="formError" severity="error">{{ formError }}</Message>

                <div class="actions">
                    <Button type="button" label="Vazgeç" severity="secondary" text @click="dialogVisible = false" />
                    <Button type="submit" label="Kaydet" icon="pi pi-check" :loading="saving" />
                </div>
            </form>
        </Dialog>
    </div>
</template>

<style scoped>
    .toolbar {
        display: flex;
        justify-content: space-between;
        align-items: center;
        gap: 0.5rem;
        margin-bottom: 1rem;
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

    .actions {
        display: flex;
        justify-content: flex-end;
        gap: 0.5rem;
        margin-top: 0.5rem;
    }
</style>