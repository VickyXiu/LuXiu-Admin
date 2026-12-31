<script setup lang="ts">
import { MessagePlugin } from 'tdesign-vue-next'
import { ChevronLeftIcon as ArrowLeft } from 'tdesign-icons-vue-next'
import { ref, onMounted, onBeforeUnmount, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useSessionStore, type Identity } from '../composables/sessionStore'
import LoginVerification from '../components/LoginVerification.vue'
import '../styles/login.css'
import { consume } from '../api/oauth'
import { displayError, request } from '../../../utils/apiClient'
import { t } from '../../configuration/composables/messageStore'
import type { CallbackResult } from '../../../types/v1.generated'

const session = useSessionStore()
const route = useRoute()
const router = useRouter()
const error = ref('')
const binding = ref(false)
const controller = new AbortController()
const busy = ref(false)
onBeforeUnmount(() => {
  controller.abort()
  if (!binding.value) session.cancelSignIn()
})
function enter(user: Identity) {
  return router.replace(user.mustChangePassword ? '/account' : '/home')
}
async function continueLogin(value: number | string) {
  if (busy.value) return
  busy.value = true
  try {
    const user = await session.continueSignIn(value, controller.signal)
    if (user) await enter(user)
  } finally { busy.value = false }
}
function back() {
  session.cancelSignIn()
  void router.replace('/login')
}
watch(() => session.signInFailure, failure => {
  if (failure && !binding.value) {
    MessagePlugin.error(t(failure))
    back()
  }
})
onMounted(async()=>{
  const {code,state} = route.query
  const signal = controller.signal
  try {
    const pending = consume(state)
    window.history.replaceState(window.history.state,'',window.location.pathname)
    if (!pending || typeof code!=='string' || !code) { error.value=t('authx.invalid'); return }
    const url='/auth/oauth/'+pending.providerId+'/callback'
    binding.value=pending.bind
    if (pending.bind) {
      const result=await request<CallbackResult>(url,{method:'POST',body:{code,state},signal})
      if (!result.bound) { error.value=t('authx.invalid'); return }
      MessagePlugin.success(t('authx.bound'))
      await router.replace('/account')
    } else {
      const user=await session.externalLogin(url,{code,state},signal)
      if (user) await enter(user)
    }
  } catch(e) { if (!signal.aborted) error.value=displayError(e as Error) }
})
</script>
<template>
  <main class="panel form-card callback">
    <LoginVerification v-if="session.loginStep && !binding" :busy="busy" @submit="continueLogin" @back="back" />
    <p v-else role="status">{{ error || t('authx.working') }}</p>
    <router-link v-if="error" :to="binding?'/account':'/login'"><ArrowLeft class="action-glyph" aria-hidden="true" />{{ t(binding?'authx.back':'identity.login.submit') }}</router-link>
  </main>
</template>
<style scoped>.callback { margin:15vh auto; width:min(440px,94vw); text-align:center }</style>
