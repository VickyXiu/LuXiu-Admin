import { onTestFinished } from 'vitest'
import { config } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { MessagePlugin } from 'tdesign-vue-next'
import { useSessionStore, type Identity } from '../src/modules/tenancy/composables/sessionStore'

/** 页面和公共分页使用同一个注入的工作区，避免仅设置全局 Pinia 时漏测组件注入。 */
export function setupOaSession() {
  const pinia = createPinia()
  const plugins = config.global.plugins
  config.global.plugins = [...plugins, pinia]
  onTestFinished(() => {
    config.global.plugins = plugins
    MessagePlugin.closeAll()
  })
  setActivePinia(pinia)
  const session = useSessionStore()
  session.current = {userId:'10', tenantId:'8', originTenantId:'8', tenant:{id:'8'}} as Identity
  session.allowed = () => true
  return session
}
