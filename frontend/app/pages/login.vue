<script setup lang="ts">
    definePageMeta({ layout: false })
    const { login } = useAuth()

    const username = ref('')
    const password = ref('')
    const loading = ref(false)
    const error = ref('')

    async function submit() {
        error.value = ''
        loading.value = true
        try {
            await login(username.value, password.value)
            await navigateTo('/')
        } catch (e: any) {
            // Backend hataları RFC 7807 biçiminde döner: { title, detail, ... }
            error.value = e?.data?.detail ?? e?.data?.title ?? 'Giriş yapılamadı.'
        } finally {
            loading.value = false
        }
    }
</script>

<template>
    <div class="login">
        <h1>StokCari</h1>
        <form @submit.prevent="submit">
            <label for="username">Kullanıcı adı</label>
            <InputText id="username" v-model="username" autocomplete="username" fluid />

            <label for="password">Parola</label>
            <Password v-model="password" input-id="password" :feedback="false" toggle-mask
                      autocomplete="current-password" fluid />

            <Message v-if="error" severity="error">{{ error }}</Message>

            <Button type="submit" label="Giriş yap" icon="pi pi-sign-in" :loading="loading" />
        </form>
    </div>
</template>

<style scoped>
    .login {
        max-width: 360px;
        margin: 4rem auto;
    }

    form {
        display: flex;
        flex-direction: column;
        gap: 0.75rem;
    }
</style>