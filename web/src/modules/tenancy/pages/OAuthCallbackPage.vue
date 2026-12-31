<script setup lang="ts">
import { MessagePlugin } from 'tdesign-vue-next'
import { ChevronLeftIcon as ArrowLeft } from 'tdesign-icons-vue-next'
import { ref, onMounted, onBeforeUnmount } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { useSessionStore } from '../composables/sessionStore'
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
onBeforeUnmount(()=>controller.abort())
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
      await router.replace(user.mustChangePassword?'/account':'/home')
    }
  } catch(e) { if (!signal.aborted) error.value=displayError(e as Error) }
})
</script>
<template>
  <main class="panel form-card callback">
    <p role="status">{{ error || t('authx.working') }}</p>
    <router-link v-if="error" :to="binding?'/account':'/login'"><ArrowLeft class="action-glyph" aria-hidden="true" />{{ t(binding?'authx.back':'identity.login.submit') }}</router-link>
  </main>
</template>
<style scoped>.callback { margin:15vh auto; width:min(440px,94vw); text-align:center }</style>
