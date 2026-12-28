<script setup lang="ts">
import { Link, Remove, Close, Check } from '@element-plus/icons-vue'
import { computed, onMounted, ref } from 'vue'
import AuthProviderIcon from './AuthProviderIcon.vue'
import { PageDialog } from '../../../components/PageOverlays'
import { ElButton, ElInput, ElMessage } from 'element-plus'
import { request } from '../../../utils/apiClient'
import type { UserIdentity, ProviderOptions, ProviderChoice, LdapLoginInput } from '../../../types/v1.generated'
import { t } from '../../localization/messages'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { authorize, oauthChoices } from '../oauth'
import ListQueryError from '../../../components/ListQueryError.vue'
import { useSnapshot } from '../../collaboration/activity'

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
    ElMessage.success(t('authx.bound'))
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
      <span>{{ item.externalName || item.externalId }}</span>
      <time>{{ item.boundAt && new Date(item.boundAt).toLocaleString() }}</time>
      <el-button :icon="Remove" :disabled="busy || disabled" @click="unlink(item.id!)">{{ t('authx.unbind') }}</el-button>
    </div>
    <template v-if="data">
      <div class="binding" v-for="p in available" :key="p.id">
        <AuthProviderIcon :type="p.providerType" /><span>{{ p.name }}</span>
        <el-button :icon="Link" :disabled="busy || disabled" @click="p.providerType==='LDAP' ? ldap=p : perform(()=>authorize(p.id!,tenantCode,true))">{{ t('authx.bind') }}</el-button>
      </div>
    </template>
  </section>
  <PageDialog v-if="ldap" :model-value="true" :title="t('authx.bindLdap') + ' · ' + ldap.name" width="min(420px,94vw)" :before-close="() => !busy && close()">
    <form id="ldap-binding" class="form-grid" @submit.prevent="bind">
      <label>{{ t('identity.login.username') }}<el-input v-model="account" autocomplete="off" :disabled="busy" required /></label>
      <label>{{ t('identity.login.password') }}<el-input v-model="password" type="password" autocomplete="off" :disabled="busy" required /></label>
    </form>
    <template #footer>
      <el-button :icon="Close" :disabled="busy" @click="close">{{ t('common.cancel') }}</el-button>
      <el-button :icon="Check" type="primary" native-type="submit" form="ldap-binding" :loading="busy" :disabled="disabled || !account.trim() || !password">{{ t('authx.bind') }}</el-button>
    </template>
  </PageDialog>
</template>
<style scoped>
.binding { display:flex; align-items:center; flex-wrap:wrap; gap:10px; padding-block:10px; border-bottom:1px solid var(--hair); overflow-wrap:anywhere }
.binding button { margin-inline-start:auto }
</style>
