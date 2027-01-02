<script setup lang="ts">
import { PageDialog } from '../../../components/PageOverlays'
import { vNativeField } from '../../../components/nativeField'
import { Button as TButton, Input as TInput, MessagePlugin } from 'tdesign-vue-next'
import { LinkIcon as Link, LinkUnlinkIcon as Remove, CloseIcon as Close, CheckIcon as Check } from 'tdesign-icons-vue-next'
import { computed, onMounted, ref } from 'vue'
import AuthProviderIcon from './AuthProviderIcon.vue'
import { dateTime, relationName } from '../../../utils/displayFormatters'
import { request } from '../../../utils/apiClient'
import type { UserIdentity, ProviderOptions, ProviderChoice, LdapLoginInput } from '../../../types/v1.generated'
import { t } from '../../configuration/composables/messageStore'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { authorize, oauthChoices } from '../api/oauth'
import ListQueryError from '../../../components/ListQueryError.vue'
import { useSnapshot } from '../../collaboration/composables/useActivity'

const props=defineProps<{tenantCode:string; disabled:boolean}>()
const {busy,perform}=useRecordAction()
const {data,load,error}=useSnapshot<UserIdentity[]>('/account/bindings')
const choices=ref<ProviderChoice[]>([])
const available=computed(()=>choices.value.filter(p=>!data.value?.some(i=>i.providerId===p.id)))
onMounted(()=>{
  void load()
  void perform(async()=>{
    const result=await request<ProviderOptions>('/auth/providers',{query:{tenantCode:props.tenantCode}})
    const providers = result.providers ?? []
    choices.value = [...providers.filter(p => p.providerType==='LDAP'), ...oauthChoices(providers)]
  })
})
const ldap = ref<ProviderChoice>()
const account = ref('')
const password = ref('')
function bindingName(item:UserIdentity) {
  const name = relationName(item.externalId?.trim(), item.externalName)
  return name && !/^\d+$/.test(name) ? name : '—'
}
function close() {
  ldap.value = undefined
  password.value = account.value = ''
}
function bind() {
  if (!ldap.value?.id || busy.value || props.disabled || !account.value.trim() || !password.value) return
  const body:LdapLoginInput = { providerId:ldap.value.id, account:account.value.trim(), password:password.value, tenantCode:props.tenantCode }
  password.value = ''
  void perform(async()=>{
    await request('/account/bindings/ldap',{method:'POST',body})
    close()
    MessagePlugin.success(t('authx.bound'))
    await load()
  })
}
function unlink(id:string) {
  void perform(async()=>{
    await request('/account/bindings/'+id,{method:'DELETE'})
    await load()
  },t('authx.remove'))
}
</script>
<template>
  <section v-if="error || data?.length || available.length">
    <h2>{{ t('authx.bindings') }}</h2>
    <ListQueryError :error="error" retryable @retry="load()" />
    <div class="binding" v-for="item in data" :key="item.id">
      <AuthProviderIcon :type="item.providerType" />
      <strong>{{ t('authx.'+item.providerType) }}</strong>
      <span>{{ bindingName(item) }}</span>
      <time>{{ dateTime(item.boundAt) }}</time>
      <t-button :disabled="busy || disabled" @click="unlink(item.id!)" variant="outline" theme="default"><template #icon><component :is="Remove" /></template>{{ t('authx.unbind') }}</t-button>
    </div>
    <template v-if="data">
      <div class="binding" v-for="p in available" :key="p.id">
        <AuthProviderIcon :type="p.providerType" /><span>{{ p.name }}</span>
        <t-button :disabled="busy || disabled" @click="p.providerType==='LDAP' ? ldap=p : perform(()=>authorize(p.id!,tenantCode,true))" variant="outline" theme="default"><template #icon><component :is="Link" /></template>{{ t('authx.bind') }}</t-button>
      </div>
    </template>
  </section>
  <PageDialog v-if="ldap" :model-value="true" :title="t('authx.bindLdap') + ' · ' + ldap.name" width="min(420px,94vw)"
    :show-close="!busy" :close-on-click-modal="!busy" :close-on-press-escape="!busy" @close="!busy && close()">
    <form id="ldap-binding" class="form-grid" @submit.prevent="bind">
      <label>{{ t('audit.userEntity') }}<t-input v-native-field v-model="account" autocomplete="off" :disabled="busy" required /></label>
      <label>{{ t('identity.login.password') }}<t-input v-native-field v-model="password" type="password" autocomplete="off" :disabled="busy" required /></label>
    </form>
    <template #footer>
      <t-button :disabled="busy" @click="close" variant="outline" theme="default"><template #icon><component :is="Close" /></template>{{ t('common.cancel') }}</t-button>
      <t-button theme="primary" type="submit" form="ldap-binding" :loading="busy" :disabled="disabled || !account.trim() || !password"><template #icon><component :is="Check" /></template>{{ t('authx.bind') }}</t-button>
    </template>
  </PageDialog>
</template>
<style scoped>
.binding { display:flex; align-items:center; flex-wrap:wrap; gap:12px; padding-block:12px; border-bottom:1px solid var(--hair); overflow-wrap:anywhere }
.binding button { margin-inline-start:auto }
</style>
