<!-- 入口组件。运行配置有效时由路由加载对应身份域的页面。 -->
<script setup lang="ts">
import { ConfigProvider as TConfigProvider, Alert as TAlert, Button as TButton, type AnimationType } from 'tdesign-vue-next'
import { RefreshIcon as RefreshRight } from 'tdesign-icons-vue-next'
import { computed, onUnmounted, provide, watchEffect } from 'vue'
import { useMediaQuery } from '@vueuse/core'
import { finishThemeTransition, motionDisabledKey } from './appearance/motion'
import en from 'tdesign-vue-next/es/locale/en_US'
import { useOverlayKeys } from './hooks/useOverlayKeys'
import { tableStripeKey } from './hooks/workspaceState'
import { useWorkspaceOptions } from './layout/useWorkspaceOptions'
import { useAppearance, useBrandFavicon } from './appearance/useAppearance'
import { useSessionStore } from './modules/tenancy/composables/sessionStore'
import { localeState, t } from './modules/configuration/composables/localeStore'
import zhCn from 'tdesign-vue-next/es/locale/zh_CN'
import { readApiConfiguration } from './utils/apiClient'

useAppearance()
const session = useSessionStore()
const workspace = useWorkspaceOptions()
provide(tableStripeKey, computed(() => workspace.preferences.tableStripe))
const reduced = useMediaQuery('(prefers-reduced-motion: reduce)')
const motionDisabled = computed(() => reduced.value || !workspace.preferences.motionEnabled)
provide(motionDisabledKey, motionDisabled)
// 弹窗和下拉菜单可挂载到 body，间距变量必须从文档根节点继承。
const root = document.documentElement
watchEffect(() => {
  root.dataset.density = workspace.preferences.tableDensity
  root.classList.toggle('motion-off', motionDisabled.value)
  root.dataset.dialogTransition = workspace.preferences.dialogTransition
  root.dataset.themeTransition = workspace.preferences.themeTransition
  if (motionDisabled.value) finishThemeTransition()
})
onUnmounted(() => {
  delete root.dataset.density
  delete root.dataset.dialogTransition
  delete root.dataset.themeTransition
  root.classList.remove('motion-off')
})
useBrandFavicon(() => session.brand.logoUrl)
useOverlayKeys()
const english = computed(() => localeState.code.toLowerCase().startsWith('en'))
const componentLocale = computed(() => {
  const pack = english.value ? en : zhCn
  // TDesign locale packs use readonly tuples while the provider accepts mutable arrays.
  const { months, quarters, weekdays } = pack.datePicker
  // TDesign Dialog 的 Vue 过渡在启用 fade 时固定等待 300ms，CSS 关闭动画无法取消这段等待。
  const exclude: AnimationType[] = motionDisabled.value ? ['fade','expand','ripple']
    : workspace.preferences.dialogTransition === 'none' ? ['fade'] : []
  return { ...pack, animation:{ exclude }, rate:{ ...pack.rate, rateText:[...pack.rate.rateText] }, datePicker:{ ...pack.datePicker, months:[...months], quarters:[...quarters], weekdays:[...weekdays] } }
})
const { error: apiConfigurationError } = readApiConfiguration()

/** 配置变更后重新进入原链接，路由守卫在读取成功后再请求会话。 */
function retryConfiguration() {
  window.location.reload()
}
</script>

<template>
  <t-config-provider :global-config="componentLocale">
    <main v-if="apiConfigurationError" class="api-configuration-alert">
      <t-alert
        :title="t('startup.error')"
        :message="apiConfigurationError"
        theme="error"
      />
      <t-button theme="primary" @click="retryConfiguration"><template #icon><component :is="RefreshRight" /></template>{{ t('startup.retry') }}</t-button>
    </main>
    <router-view v-else />
  </t-config-provider>
</template>

<style scoped>
.api-configuration-alert {
  max-width: 720px;
  margin: 24px auto;
  padding-inline: 16px;
}
.api-configuration-alert .t-button { margin-block-start: 1rem; }
</style>
