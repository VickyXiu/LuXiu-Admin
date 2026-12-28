<script setup lang="ts">
import { House, Right } from '@element-plus/icons-vue'
import { t } from '../modules/localization/messages'
import { hasAccessToken } from '../utils/apiClient'
const signedIn = hasAccessToken()
</script>
<template>
  <main class="missing-page">
    <section class="panel">
      <h1>404 · {{ t('workspace.notFound') }}</h1>
      <p>{{ t('workspace.missingLink') }}</p>
      <router-link :to="signedIn ? '/home' : '/login'"><component :is="signedIn ? House : Right" class="action-glyph" aria-hidden="true" />{{ t(signedIn ? 'workbench.home.title' : 'identity.login.submit') }}</router-link>
    </section>
  </main>
</template>
<style scoped>
.missing-page { display:grid; place-items:center; min-height:100dvh; padding:16px }
.panel { padding:24px; text-align:center; overflow-wrap:anywhere }
h1 { font-size:22px }
</style>
