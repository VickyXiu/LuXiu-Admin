<script setup lang="ts">
import { HomeIcon, ArrowRightIcon } from 'tdesign-icons-vue-next'
import { Button as TButton } from 'tdesign-vue-next'
import { t } from '../modules/configuration/composables/messageStore'
import { hasAccessToken } from '../utils/apiClient'
const signedIn = hasAccessToken()
</script>
<template>
  <main class="grid min-h-dvh place-items-center p-4">
    <section class="panel max-w-full p-6 text-center [overflow-wrap:anywhere]">
      <h1 class="text-[22px]">404 · {{ t('workspace.notFound') }}</h1>
      <p>{{ t('workspace.missingLink') }}</p>
      <router-link :to="signedIn ? '/home' : '/login'" custom v-slot="{ href, navigate }">
        <t-button theme="primary" :href="href" @click="navigate">
          <template #icon><component :is="signedIn ? HomeIcon : ArrowRightIcon" /></template>
          {{ t(signedIn ? 'workbench.home.title' : 'identity.login.submit') }}
        </t-button>
      </router-link>
    </section>
  </main>
</template>
