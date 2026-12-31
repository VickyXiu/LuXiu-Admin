import { VueQueryPlugin } from '@tanstack/vue-query'
import { queryClient } from './utils/queryClient'
/** 入口 --> 装配 Vue、Pinia 和路由。界面组件在各页面按需加载。 */
import { createApp, defineAsyncComponent } from 'vue'
import { registerAccessDirectives } from './directives/access'
import { createPinia } from 'pinia'
import './assets/styles/tailwind.css'
import 'tdesign-vue-next/es/style/index.css'
import './assets/styles/palettes.css'
import './assets/styles/base.css'
import './assets/styles/motion.css'
import './assets/styles/tokens.css'
import { initializeAppearance } from './appearance/useAppearance'
import { browserLocale, localeState, t } from './modules/configuration/composables/localeStore'
import { i18n } from './modules/configuration/composables/messageStore'
import App from './App.vue'
import { loadLanguages } from './modules/configuration/composables/activeLanguagesStore'
import { createRoutes } from './router/index'
import { loadApiConfiguration, readApiConfiguration } from './utils/apiClient'

declare module 'vue' {
  interface GlobalComponents {
    QrCodeCanvas: typeof import('./components/QrCodeCanvas.vue')['default']
    VideoPlayer: typeof import('./components/VideoPlayer.vue')['default']
  }
}

/** 先加载环境配置，再启动页面和会话路由，确保首次业务请求使用正确地址。 */
async function startApplication() {
  // 先按浏览器偏好加载本地资源，配置请求也可显示对应语言的错误。
  localeState.code = browserLocale() === 'en-US' ? 'en-US' : 'zh-CN'
  document.documentElement.lang = localeState.code
  const controller = new AbortController()
  const message = document.querySelector('#config-load-message')
  if (message) message.textContent = t('startup.loading')
  const cancel = document.querySelector<HTMLButtonElement>('#cancel-config-load')
  if (cancel) {
    cancel.textContent = t('startup.cancel')
    cancel.hidden = false
    cancel.addEventListener('click', () => controller.abort(), { once: true })
  }
  await loadApiConfiguration(controller.signal)
  const app = createApp(App)
  const pinia = createPinia()
  app.use(pinia)
  registerAccessDirectives(app, pinia)
  app.component('QrCodeCanvas', defineAsyncComponent(() => import('./components/QrCodeCanvas.vue')))
  app.component('VideoPlayer', defineAsyncComponent(() => import('./components/VideoPlayer.vue')))
  app.use(i18n)
  app.use(VueQueryPlugin, { queryClient })
  if (!readApiConfiguration().error) {
    // 在首个菜单和字典请求前确定有效语种。服务暂不可用时使用内置资源。
    await loadLanguages(AbortSignal.timeout(3000),undefined,false,new URLSearchParams(location.search).get('tenantCode')?.trim()).catch(() => {})
    app.use(createRoutes(pinia))
  }
  app.mount('#app')
}

initializeAppearance()
void startApplication()
