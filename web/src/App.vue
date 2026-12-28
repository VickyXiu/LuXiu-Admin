<!-- 入口组件。运行配置有效时由路由加载对应身份域的页面。 -->
<script setup lang="ts">
import { RefreshRight } from '@element-plus/icons-vue'
import { ElAlert, ElButton, ElConfigProvider } from 'element-plus'
import { computed, provide, watchEffect } from 'vue'
import { useMediaQuery } from '@vueuse/core'
import { motionDisabledKey } from './appearance/motion'
import en from 'element-plus/es/locale/lang/en'
import { useOverlayKeys } from './hooks/useOverlayKeys'
import { tableStripeKey } from './hooks/workspaceState'
import { useWorkspaceOptions } from './layout/useWorkspaceOptions'
import { useAppearance, useBrandFavicon } from './appearance/useAppearance'
import { useSessionStore } from './modules/identity/stores/sessionStore'
import { localeState, t } from './modules/localization/locale'
import zhCn from 'element-plus/es/locale/lang/zh-cn'
import { readApiConfiguration } from './utils/apiClient'

useAppearance()
const session = useSessionStore()
const workspace = useWorkspaceOptions()
provide(tableStripeKey, computed(() => workspace.preferences.tableStripe))
const reduced = useMediaQuery('(prefers-reduced-motion: reduce)')
const motionDisabled = computed(() => reduced.value || !workspace.preferences.motionEnabled)
provide(motionDisabledKey, motionDisabled)
// 弹窗和下拉菜单可挂载到 body，间距变量必须从文档根节点继承。
watchEffect(onCleanup => {
  const root = document.documentElement
  root.dataset.density = workspace.preferences.tableDensity
  root.classList.toggle('motion-off', motionDisabled.value)
  root.dataset.dialogTransition = workspace.preferences.dialogTransition
  root.dataset.themeTransition = workspace.preferences.themeTransition
  onCleanup(() => {
    delete root.dataset.density
    delete root.dataset.dialogTransition
    delete root.dataset.themeTransition
    root.classList.remove('motion-off')
  })
})
useBrandFavicon(() => session.brand.logoUrl)
useOverlayKeys()
const componentLocale = computed(() => localeState.code.toLowerCase().startsWith('en') ? en : zhCn)
const { error: apiConfigurationError } = readApiConfiguration()

/** 配置变更后重新进入原链接，路由守卫在读取成功后再请求会话。 */
function retryConfiguration() {
  window.location.reload()
}
</script>

<template>
  <el-config-provider :locale="componentLocale" :size="workspace.componentSize">
    <main v-if="apiConfigurationError" class="api-configuration-alert">
      <el-alert
        :title="t('startup.error')"
        :description="apiConfigurationError"
        type="error"
        :closable="false"
        show-icon
      />
      <el-button :icon="RefreshRight" type="primary" @click="retryConfiguration">{{ t('startup.retry') }}</el-button>
    </main>
    <router-view v-else />
  </el-config-provider>
</template>

<style scoped>
.api-configuration-alert {
  max-width: 720px;
  margin: 24px auto;
  padding-inline: 16px;
}
.api-configuration-alert .el-button { margin-block-start: 1rem; }
</style>
