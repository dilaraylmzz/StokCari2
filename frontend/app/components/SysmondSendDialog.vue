<script setup lang="ts">
    // SysmondAX'e gönderim: önce onay sorar, sonra sonucu gösterir. Stok, cari ve fiş ekranlarında ortak kullanılır.
    const props = defineProps<{
        kind: 'stocks' | 'accounts' | 'receipts' // istek yolu: /api/integration/sysmond/{kind}/{id}
        id: string | null
        title: string // pencerede gösterilecek kayıt, ör. "ELMA - Elma"
        undo?: boolean // iptal edilmiş fiş: SysmondAX'te işleme geri alınır
    }>()

    // v-model:visible ile açılıp kapanır
    const visible = defineModel<boolean>('visible', { required: true })

    type Outcome = 'Created' | 'Matched' | 'AlreadyLinked' | 'Undone' | 'AlreadyUndone'

    // Backend'deki SysmondSendResultDto'nun karşılığı
    interface SendResult {
        sysmondId: string
        outcome: Outcome
    }

    const outcomeText: Record<Outcome, string> = {
        Created: 'SysmondAX\'te yeni kayıt oluşturuldu.',
        Matched: 'SysmondAX\'te aynı kodla kayıt zaten vardı; yeniden oluşturulmadı, eşleştirildi.',
        AlreadyLinked: 'Bu kayıt daha önce gönderilmişti; SysmondAX\'e istek atılmadı.',
        Undone: 'İptal edilen fişin SysmondAX\'teki işlemesi geri alındı.',
        AlreadyUndone: 'Fişin işlemesi daha önce geri alınmıştı; istek atılmadı.'
    }

    const api = useApi()
    const busy = ref(false)
    const error = ref('')
    const result = ref<SendResult | null>(null)

    // Pencere her açıldığında önceki sonuç ve hata temizlenir
    watch(visible, v => {
        if (v) {
            error.value = ''
            result.value = null
        }
    })

    async function send() {
        if (!props.id) return
        busy.value = true
        error.value = ''
        try {
            result.value = await api<SendResult>(`/api/integration/sysmond/${props.kind}/${props.id}`, { method: 'POST' })
        } catch (e) {
            error.value = apiErrorMessage(e) // ör. SysmondAX'ten gelen doğrulama hatası
        } finally {
            busy.value = false
        }
    }
</script>

<template>
    <Dialog v-model:visible="visible" modal header="SysmondAX'e gönder" :style="{ width: '28rem' }">
        <template v-if="!result">
            <template v-if="undo">
                <p><b>{{ title }}</b> iptali SysmondAX'e gönderilsin mi?</p>
                <p class="hint">
                    SysmondAX'teki fişin işlemesi geri alınır ve oradaki stok miktarı eski haline döner.
                    Fiş SysmondAX'te silinmez, taslağa döner.
                </p>
            </template>
            <template v-else>
                <p><b>{{ title }}</b> SysmondAX'e gönderilsin mi?</p>
                <p v-if="kind === 'receipts'" class="hint">
                    Fiş SysmondAX'te stok fişi olarak işlenir ve oradaki stok miktarı değişir.
                    Fişin stoğu daha önce gönderilmemişse önce stok gönderilir.
                </p>
            </template>
        </template>
        <Message v-else severity="success">{{ outcomeText[result.outcome] }}</Message>

        <Message v-if="error" severity="error">{{ error }}</Message>

        <div class="actions">
            <template v-if="!result">
                <Button label="Vazgeç" severity="secondary" text @click="visible = false" />
                <Button label="Gönder" icon="pi pi-send" :loading="busy" @click="send" />
            </template>
            <Button v-else label="Kapat" @click="visible = false" />
        </div>
    </Dialog>
</template>

<style scoped>
    .hint {
        color: #64748b;
        font-size: 0.9rem;
    }

    .actions {
        display: flex;
        justify-content: flex-end;
        gap: 0.5rem;
        margin-top: 0.5rem;
    }
</style>