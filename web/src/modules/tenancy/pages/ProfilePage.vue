<script setup lang="ts">
import { vNativeField } from '../../../components/nativeField'
import { Button as TButton, Input as TInput, Alert as TAlert, MessagePlugin } from 'tdesign-vue-next'
import { CheckIcon as Check, DeleteIcon as Delete, MailIcon as Message } from 'tdesign-icons-vue-next'
import { computed, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import { displayError, request, type Row } from '../../../utils/apiClient'
import { useSessionStore } from '../composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'
import { usePageGuard } from '../../../hooks/workspaceState'
import SysDict from '../../../components/SysDict.vue'
import AccountBindings from '../components/AccountBindings.vue'
import TotpSettings from '../components/TotpSettings.vue'
import ProfileAvatar from '../components/ProfileAvatar.vue'
import type { Identity } from '../composables/sessionStore'
import { useRequestError } from '../../../hooks/useRequestError'

const showRequestError = useRequestError()
const session = useSessionStore()
const router = useRouter()
const profile = ref<Row>({})
const identity = computed(() => {
  const current = session.current
  const parts = [session.tenant?.name, current?.orgName, current?.account,
    profile.value.realName || current?.realName, current?.nickName]
  return [...new Set(parts.map(value => value?.trim()).filter(Boolean))]
})
const oldPassword = ref('')
const newPassword = ref('')
const repeat = ref('')
const mismatch = ref(false)
const error = ref('')
const saving = ref(false)
const redirecting = ref(false)
const showSettings = computed(() => session.current && !session.current.mustChangePassword && !redirecting.value)
const fields = { realName:'space.realName', nickName:'space.nickName', email:'common.email', phone:'profile.phone' }
const original = ref('')
const changed = () => !!original.value && original.value !== JSON.stringify(profile.value)
function fill(data:Identity) {
  profile.value = Object.fromEntries(Object.keys(fields).map(key => [key,data[key as keyof Identity] ?? '']))
  if (data.gender != null) profile.value.gender = data.gender
  verified.value = data.emailVerified === true
  original.value = JSON.stringify(profile.value)
}
const verified = ref(false)
async function clearPreference() {
  if (saving.value) return
  saving.value = true
  try {
    await request('/account/language',{method:'PUT',body:{code:null}})
    MessagePlugin.success(t('common.saved'))
  } catch (e) { showRequestError(e) }
  finally { saving.value = false }
}
async function verify() {
  if (saving.value || !profile.value.email) return
  saving.value = true
  try {
    await request('/account/email',{method:'PUT',body:{email:profile.value.email}})
    MessagePlugin.success(t('profile.mailSent'))
  } catch (e) { showRequestError(e) }
  finally { saving.value = false }
}
function setAvatar(avatar:string) {
  if (session.current) session.current = { ...session.current, avatar, hasAvatar:!!avatar }
}
async function update() {
  if (saving.value || !session.current || !changed()) return
  if (profile.value.phone && !/^[0-9+() -]{5,32}$/.test(profile.value.phone)) return MessagePlugin.error(t('profile.invalidPhone'))
  saving.value = true
  try {
    const result = await request<Identity>('/account/profile', { method:'PUT', body:profile.value })
    fill(result)
    session.current = { ...session.current, realName:result.realName, nickName:result.nickName, email:result.email, gender:result.gender, emailVerified:result.emailVerified }
    MessagePlugin.success(t('profile.saved'))
  } catch (e) { showRequestError(e) }
  finally { saving.value = false }
}
usePageGuard(() => changed() || !!(oldPassword.value || newPassword.value || repeat.value), () => saving.value)
onMounted(async () => {
  try { fill(await request<Identity>('/account/profile')) }
  catch (e) { error.value = displayError(e as Error) }
})
function finishPasswordChange() {
  oldPassword.value = newPassword.value = repeat.value = error.value = ''
  mismatch.value = saving.value = false
  redirecting.value = true
}
async function submit() {
  if (saving.value || redirecting.value || !newPassword.value) return
  error.value = ''
  mismatch.value = repeat.value !== newPassword.value
  if (mismatch.value) return
  saving.value = true
  // 首次改密时会替换会话。进入首页前不要短暂挂载本人密钥、外部身份或其提交守卫。
  redirecting.value = !!session.current?.mustChangePassword
  try {
    await session.changePassword({ oldPassword: oldPassword.value || undefined, newPassword: newPassword.value })
    finishPasswordChange()
    MessagePlugin.success(t('entry.updated'))
    await router.replace('/home')
  } catch (e) {
    if (session.current) error.value = displayError(e as Error)
    else {
      finishPasswordChange()
      await router.replace('/login')
    }
  } finally {
    saving.value = false
    redirecting.value = false
  }
}
</script>
<template>
  <section class="panel form-card profile">
    <h1>{{ t('common.account') }}</h1>
    <p class="account-identity-line flex min-w-0 flex-wrap items-center gap-x-1 gap-y-1">
      <span v-for="(part, index) in identity" :key="part" class="inline-block max-w-full wrap-anywhere">{{ index ? ' · ' : '' }}{{ part }}</span>
    </p>
    <template v-if="session.current && showSettings && original">
      <t-button v-if="session.inOriginTenant" :disabled="saving" @click="clearPreference" variant="outline" theme="default"><template #icon><component :is="Delete" /></template>{{ t('wave.preferenceClear') }}</t-button>
      <ProfileAvatar :url="session.current.avatar" :name="session.current.realName || profile.realName || session.current.account || ''" :disabled="saving" @saved="setAvatar" />
      <form class="form-grid" @submit.prevent="update">
        <h2 class="full-line">{{ t('profile.details') }}</h2>
        <label v-for="(label,key) in fields" :key="key">{{ t(label) }}
          <t-input v-native-field v-model="profile[key]" :disabled="saving" :maxlength="key === 'phone' ? 32 : key === 'email' ? 128 : 64" :inputmode="key === 'email' ? 'email' : 'text'" :required="key === 'realName'" />
        </label>
        <div class="field-label">{{ t('profile.gender') }}
          <SysDict v-model="profile.gender" mode="select" code="gender" numeric :disabled="saving" :aria-label="t('profile.gender')" />
        </div>
        <div class="inline-actions">
          <span v-if="profile.email">{{ t(verified && profile.email === session.current.email ? 'profile.mail' : 'wave.unverified') }}</span>
          <t-button :disabled="saving || !profile.email" @click="verify" variant="outline" theme="default"><template #icon><component :is="Message" /></template>{{ t('profile.verify') }}</t-button>
        </div>
        <div class="inline-actions">
          <t-button theme="primary" type="submit" :disabled="!changed()" :loading="saving"><template #icon><component :is="Check" /></template>{{ t('common.save') }}</t-button>
        </div>
      </form>
    </template>
    <form class="form-grid" @input="mismatch=false" @submit.prevent="submit">
      <h2 class="full-line">{{ t(session.current?.mustChangePassword ? 'profile.first' : 'profile.password') }}</h2>
      <label class="full-line">{{ t('profile.current') }}<t-input v-native-field v-model="oldPassword" type="password" autocomplete="current-password" :required="!session.current?.mustChangePassword" /></label>
      <label>{{ t('entry.newPassword') }}<t-input v-native-field v-model="newPassword" type="password" autocomplete="new-password" required /></label>
      <label data-field="repeat">
        {{ t('entry.confirmPassword') }}
        <t-input v-native-field v-model="repeat" type="password" autocomplete="new-password" required :aria-invalid="mismatch" />
        <Transition name="form-feedback">
          <span v-if="mismatch" class="field-error" role="alert">{{ t('entry.mismatch') }}</span>
        </Transition>
      </label>
      <Transition name="form-feedback"><t-alert v-if="error" theme="error" :title="error" /></Transition>
      <div class="inline-actions">
        <t-button theme="primary" type="submit" :loading="saving"><template #icon><component :is="Check" /></template>{{ t('entry.save') }}</t-button>
      </div>
    </form>
    <TotpSettings v-if="showSettings" :disabled="saving || changed() || !!(oldPassword || newPassword || repeat)" />
    <AccountBindings v-if="showSettings && session.tenant && session.inOriginTenant"
      :tenant-code="session.tenant.code" :disabled="saving || changed() || !!(oldPassword || newPassword || repeat)" />
  </section>
</template>
<style scoped>
.profile { display:grid; grid-template-columns:minmax(0,1fr); gap:16px; max-width:760px; margin:auto }
.account-identity-line { color:var(--text); line-height:1.6 }
.profile > .t-button { justify-self:start }
.profile h2 { margin-block-end:0 }
</style>
