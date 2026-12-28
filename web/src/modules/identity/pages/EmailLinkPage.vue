<script setup lang="ts">
import { ArrowLeft, Check, Key } from '@element-plus/icons-vue'
import { computed, ref, shallowRef, watch } from 'vue'
import { useRoute } from 'vue-router'
import { ElButton, ElInput } from 'element-plus'
import { displayError, request } from '../../../utils/apiClient'
import { t } from '../../localization/messages'
const route = useRoute()
const recover = computed(() => route.path === '/recover')
const title = computed(() => t(recover.value ? 'wave.recover' : 'wave.confirmMail'))
const password = ref('')
const repeat = ref('')
const pending = ref(false)
const done = ref(false)
const failure = shallowRef<Error>()
const token = computed(() => typeof route.query.token === 'string' ? route.query.token.trim() : '')
watch(() => route.fullPath, () => { password.value = repeat.value = ''; failure.value = undefined; done.value = false })
async function submit() {
  if (pending.value || !token.value || done.value || (recover.value && (!password.value || password.value !== repeat.value))) return
  const path = route.fullPath
  pending.value = true
  failure.value = undefined
  try {
    await request(recover.value ? '/auth/recover' : '/auth/confirm-email', {
      method:'POST', body:{ token:token.value, ...(recover.value ? { newPassword:password.value } : {}) },
    })
    if (path === route.fullPath) { done.value = true; password.value = repeat.value = '' }
  } catch (e) { if (path === route.fullPath) failure.value = e as Error }
  finally { pending.value = false }
}
</script>
<template>
  <main class="panel form-card mail-link">
    <h1>{{ title }}</h1>
    <p v-if="!token" role="alert">{{ t('entry.expired') }}</p>
    <p v-else-if="done" role="status">{{ t('entry.done') }}</p>
    <form v-else class="form-grid" @submit.prevent="submit">
      <template v-if="recover">
        <p>{{ t('entry.resetHint') }}</p>
        <label>{{ t('entry.newPassword') }}<el-input v-model="password" type="password" autocomplete="new-password" show-password required /></label>
        <label>{{ t('entry.confirmPassword') }}<el-input v-model="repeat" type="password" autocomplete="new-password" required /></label>
        <Transition name="form-feedback">
          <p v-if="repeat && password !== repeat" role="alert">{{ t('entry.mismatch') }}</p>
        </Transition>
      </template>
      <Transition name="form-feedback"><p v-if="failure" role="alert">{{ displayError(failure) }}</p></Transition>
      <el-button :icon="recover ? Key : Check" native-type="submit" type="primary" :loading="pending">{{ title }}</el-button>
    </form>
    <router-link to="/login" replace><ArrowLeft class="action-glyph" aria-hidden="true" />{{ t('wave.backLogin') }}</router-link>
  </main>
</template>
<style scoped>.mail-link { width:min(440px,94vw); margin:10vh auto; display:grid; gap:16px }</style>
