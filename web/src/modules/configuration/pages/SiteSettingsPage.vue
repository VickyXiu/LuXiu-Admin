<script setup lang="ts">
import { Button as TButton, Input as TInput, MessagePlugin } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import { computed, onMounted, ref } from 'vue'
import { CheckIcon as Check, DeleteIcon as Delete, ImageIcon as Picture, UploadIcon as Upload } from 'tdesign-icons-vue-next'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../composables/messageStore'
import { displayError, siteLogoUrl, request } from '../../../utils/apiClient'
import { brandTitle } from '../../tenancy/model/brand'
import { useRecordAction } from '../../../hooks/useRecordAction'
import { usePageGuard } from '../../../hooks/workspaceState'
import type { SiteBranding, SiteLogo, SiteBackground } from '../../../types/v1.generated'
import ListQueryError from '../../../components/ListQueryError.vue'
import BrandWatermark from '../../../components/BrandWatermark.vue'

const session = useSessionStore()
const writable = computed(() => session.allowed('settings.manage'))
const form = ref<SiteBranding>()
const original = ref('')
const error = ref('')
const images = ['logo','loginBackground'] as const
const background = computed(() => siteLogoUrl(form.value?.loginBackground))
const { busy, perform } = useRecordAction()
const dirty = computed(() => !!form.value && JSON.stringify(form.value) !== original.value)
usePageGuard(() => dirty.value, () => busy.value)
const limits = { title:120, viceTitle:180, watermark:120, icp:120, copyright:200 }
const logo = computed(() => siteLogoUrl(form.value?.logo))
function reset(value:SiteBranding) {
  form.value = value
  original.value = JSON.stringify(value)
}
async function load() {
  error.value = ''
  try { reset(await request<SiteBranding>('/site-settings')) }
  catch (e) { error.value = displayError(e as Error) }
}
onMounted(load)
function selectFile(field: typeof images[number]) {
  document.getElementById(field)?.click()
}
function upload(event: Event, field: typeof images[number]) {
  const input = event.target as HTMLInputElement
  const image = input.files?.[0]
  if (!image || !writable.value || busy.value) return
  input.value = ''
  const isLogo = field === 'logo'
  const target = form.value
  if (!target) return
  const extension = image.name.split('.').pop()?.toLowerCase()
  if (!image.size || image.size > (isLogo ? 2 : 5) * 1024 ** 2 || !/\.(png|jpe?g|webp)$/i.test(image.name) ||
      image.type !== 'image/' + (extension === 'jpg' ? 'jpeg' : extension)) return MessagePlugin.error(t(isLogo ? 'profile.avatarHint' : 'site.backgroundHint'))
  void perform(async () => {
    const body = new FormData()
    body.append('file',image)
    const path = isLogo
      ? (await request<SiteLogo>('/site-settings/logo',{method:'POST',body})).logo
      : (await request<SiteBackground>('/site-settings/login-background',{method:'POST',body})).loginBackground
    if (!path) throw new Error(t('client.uploadFailed'))
    target[field] = path
  })
}
function save() {
  if (!writable.value || !dirty.value || busy.value) return
  const epoch = session.epoch
  void perform(async () => {
    const saved = await request<SiteBranding>('/site-settings',{method:'PUT',body:{...form.value}})
    if (!session.current || epoch !== session.epoch) return
    reset(saved)
    const brand = {title:saved.title ?? '', viceTitle:saved.viceTitle ?? '', logo:saved.logo ?? '', watermark:saved.watermark ?? '', loginBackground:saved.loginBackground ?? null}
    session.current = {...session.current,tenant:{...session.current.tenant,...brand}}
    if (session.branding) session.branding = {...session.branding,...brand,icp:saved.icp ?? '',copyright:saved.copyright ?? ''}
    MessagePlugin.success(t('common.saved'))
  })
}
</script>
<template>
  <header class="page-heading"><h1>{{ t('site.settings') }}</h1>
    <div v-if="writable" class="heading-actions">
      <t-button theme="primary" :disabled="!dirty" :loading="busy" @click="save"><template #icon><Check /></template>{{ t('common.save') }}</t-button>
    </div>
  </header>
  <ListQueryError v-if="error" :error="error" retryable @retry="load" />
  <div v-else-if="form" class="brand-grid">
    <section class="panel brand-fields form-grid">
      <div v-for="field in images" :key="field" class="field-label">
        <span>{{ t('site.' + field) }}</span>
        <div v-if="writable" class="inline-actions">
          <input hidden type="file" :id="field" accept=".png,.jpg,.jpeg,.webp" @change="upload($event, field)" />
          <t-button theme="default" variant="outline" :disabled="busy" @click="selectFile(field)"><template #icon><Upload /></template>{{ t('common.upload') }}</t-button>
          <t-button theme="default" variant="outline" :disabled="busy || !form[field]" @click="form[field] = null"><template #icon><Delete /></template>{{ t('common.remove') }}</t-button>
          <small class="muted">{{ t(field === 'logo' ? 'profile.avatarHint' : 'site.backgroundHint') }}</small>
        </div>
        <span v-else class="muted">{{ t(form[field]?.trim() ? 'parameters.configured' : 'parameters.unconfigured') }}</span>
      </div>
      <label v-for="(max,key) in limits" :key="key" class="field-label">
        <span>{{ t(key === 'title' ? 'site.title' : 'space.' + key) }}</span>
        <t-input v-native-field :model-value="form[key] ?? undefined" @update:model-value="form[key] = String($event)" :maxlength="max" :readonly="!writable" :disabled="busy" />
      </label>
    </section>
    <section class="panel brand-preview">
      <h2>{{ t('common.preview') }}</h2>
      <div class="sample">
        <img v-if="background" class="background" :src="background" :alt="t('site.loginBackground')" />
        <BrandWatermark :user="session.current" :text="form.watermark" />
        <img v-if="logo" :src="logo" :alt="t('site.logo')" referrerpolicy="no-referrer" />
        <Picture v-else class="placeholder" />
        <strong>{{ brandTitle(form.title, session.current?.siteTitle) }}</strong>
        <span>{{ form.viceTitle }}</span>
        <footer>{{ [form.copyright,form.icp].filter(Boolean).join(' · ') }}</footer>
      </div>
    </section>
  </div>
  <p v-else>{{ t('common.loading') }}</p>
</template>
<style scoped>
.brand-grid { display:grid; grid-template-columns:minmax(0,1.2fr) minmax(0,1fr); gap:var(--gap); align-items:start }
.brand-grid > .panel { margin:0; padding:var(--panel-inset); overflow-wrap:anywhere }
.brand-fields.form-grid { grid-template-columns:minmax(0,1fr); gap:16px }
.brand-preview h2 { font-size:var(--font-emphasis); margin-bottom:16px }
/* 草稿预览覆盖工作台已保存的水印，避免两层文字重叠。 */
.sample { display:grid; position:relative; z-index:41; overflow:hidden; justify-items:center; gap:12px; padding:36px 16px 20px; text-align:center; background:var(--sub); border-radius:12px; color:var(--muted) }
.sample strong { font-size:21px; color:var(--ink) }
.sample img { max-width:100%; height:72px; object-fit:contain }
.sample .background { position:absolute; inset:0; z-index:-1; width:100%; height:100%; object-fit:cover; opacity:.38 }
.placeholder { width:56px; height:56px }
footer { margin-top:44px; font-size:var(--td-font-size-body-small) }
@media(max-width:900px) { .brand-grid { grid-template-columns:minmax(0,1fr) } }
</style>
