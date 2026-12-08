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

    // Sol tanıtım alanındaki özellik listesi
    const features = [
        { icon: 'pi pi-box', title: 'Stok takibi', text: 'Giriş ve çıkış fişleriyle anlık stok bakiyesi' },
        { icon: 'pi pi-users', title: 'Cari hesaplar', text: 'Müşteri ve tedarikçilerin borç / alacak durumu' },
        { icon: 'pi pi-sync', title: 'SysmondAX entegrasyonu', text: 'Stok, cari ve fişlerin ERP\'ye aktarımı' }
    ]
</script>

<template>
    <div class="login-page">
        <!-- Sol: tanıtım alanı -->
        <section class="hero">
            <div class="blob blob-1" />
            <div class="blob blob-2" />

            <div class="hero-content">
                <div class="brand">
                    <span class="logo"><i class="pi pi-warehouse" /></span>
                    <span>StokCari</span>
                </div>

                <h2>Stok ve cari yönetimi tek yerde.</h2>
                <p class="lead">Şirketlerinizin stoklarını, carilerini ve fişlerini kolayca takip edin.</p>

                <ul class="features">
                    <li v-for="f in features" :key="f.title">
                        <span class="feature-icon"><i :class="f.icon" /></span>
                        <div>
                            <strong>{{ f.title }}</strong>
                            <small>{{ f.text }}</small>
                        </div>
                    </li>
                </ul>
            </div>
        </section>

        <!-- Sağ: giriş formu -->
        <section class="form-side">
            <form class="card" @submit.prevent="submit">
                <h1>Hoş geldiniz</h1>
                <p class="subtitle">Devam etmek için hesabınızla giriş yapın.</p>

                <label for="username">Kullanıcı adı</label>
                <IconField>
                    <InputIcon class="pi pi-user" />
                    <InputText id="username" v-model="username" autocomplete="username"
                               placeholder="Kullanıcı adınız" fluid />
                </IconField>

                <label for="password">Parola</label>
                <Password v-model="password" input-id="password" :feedback="false" toggle-mask
                          autocomplete="current-password" placeholder="Parolanız" fluid />

                <Message v-if="error" severity="error">{{ error }}</Message>

                <Button type="submit" label="Giriş yap" icon="pi pi-sign-in" :loading="loading"
                        class="submit" fluid />
            </form>

            <p class="footer">© {{ new Date().getFullYear() }} StokCari</p>
        </section>
    </div>
</template>

<style scoped>
    .login-page {
        display: flex;
        min-height: 100vh;
        background: var(--app-surface);
    }

    /* ---- Sol tanıtım alanı */

    .hero {
        position: relative;
        flex: 1;
        display: flex;
        align-items: center;
        padding: 3rem;
        overflow: hidden;
        background: linear-gradient(135deg, #1e1b4b 0%, #312e81 55%, #4338ca 100%);
        color: #fff;
    }

    /* Arkadaki bulanık renk lekeleri (yalnızca süs) */
    .blob {
        position: absolute;
        border-radius: 50%;
        filter: blur(70px);
        opacity: 0.55;
    }

    .blob-1 {
        width: 340px;
        height: 340px;
        top: -80px;
        right: -60px;
        background: #6366f1;
    }

    .blob-2 {
        width: 300px;
        height: 300px;
        bottom: -90px;
        left: -70px;
        background: #a855f7;
    }

    .hero-content {
        position: relative;
        max-width: 460px;
    }

    .brand {
        display: flex;
        align-items: center;
        gap: 0.75rem;
        font-size: 1.4rem;
        font-weight: 700;
        margin-bottom: 3rem;
    }

    .logo {
        display: grid;
        place-items: center;
        width: 2.75rem;
        height: 2.75rem;
        border-radius: 12px;
        background: linear-gradient(135deg, #818cf8, #6366f1);
        box-shadow: 0 6px 18px rgba(99, 102, 241, 0.5);
    }

    .hero h2 {
        font-size: 2.25rem;
        line-height: 1.2;
        letter-spacing: -0.02em;
        margin: 0 0 1rem;
    }

    .lead {
        color: #c7d2fe;
        font-size: 1.05rem;
        margin: 0 0 2.5rem;
    }

    .features {
        list-style: none;
        padding: 0;
        margin: 0;
        display: flex;
        flex-direction: column;
        gap: 1.25rem;
    }

        .features li {
            display: flex;
            align-items: center;
            gap: 1rem;
        }

        .features strong {
            display: block;
        }

        .features small {
            color: #c7d2fe;
        }

    .feature-icon {
        display: grid;
        place-items: center;
        width: 2.75rem;
        height: 2.75rem;
        flex-shrink: 0;
        border-radius: 10px;
        background: rgba(255, 255, 255, 0.1);
        border: 1px solid rgba(255, 255, 255, 0.15);
    }

    /* ---- Sağ form alanı */

    .form-side {
        width: 520px;
        flex-shrink: 0;
        display: flex;
        flex-direction: column;
        align-items: center;
        justify-content: center;
        padding: 2rem;
    }

    .card {
        width: 100%;
        max-width: 380px;
        display: flex;
        flex-direction: column;
        gap: 0.6rem;
    }

        .card h1 {
            font-size: 1.75rem;
            letter-spacing: -0.01em;
            margin: 0;
        }

    .subtitle {
        color: var(--app-muted);
        margin: 0 0 1.25rem;
    }

    label {
        font-weight: 600;
        font-size: 0.9rem;
        margin-top: 0.5rem;
    }

    .submit {
        margin-top: 1rem;
        padding-block: 0.75rem;
    }

    .footer {
        margin-top: 3rem;
        color: var(--app-muted);
        font-size: 0.85rem;
    }

    /* Dar ekranda tanıtım alanı gizlenir, form ortalanır */
    @media (max-width: 1100px) {
        .hero {
            display: none;
        }

        .form-side {
            width: 100%;
        }
    }
</style>