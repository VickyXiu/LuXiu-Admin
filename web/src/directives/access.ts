import { shallowRef, watchEffect, type App, type ObjectDirective, type ShallowRef } from 'vue'
import type { Pinia } from 'pinia'
import { useSessionStore } from '../modules/tenancy/composables/sessionStore'

type Requirement = string | readonly string[]
type AccessDirective = ObjectDirective<HTMLElement, Requirement, 'all'>

// 两个指令各管一个标记，既能在同一元素上叠加，也不覆盖组件自身的 v-show、disabled 或样式。
function accessDirective(name: 'auth' | 'role', check: (code: string) => boolean): AccessDirective {
  const watchers = new WeakMap<HTMLElement, { value: ShallowRef<Requirement>; stop: () => void }>()
  return {
    beforeMount(el, binding) {
      const value = shallowRef(binding.value)
      const stop = watchEffect(() => {
        const codes = Array.isArray(value.value) ? value.value : [value.value]
        const permitted = (code: unknown) => typeof code === 'string' && !!code.trim() && check(code.trim())
        const granted = codes.length > 0 && (binding.modifiers.all ? codes.every(permitted) : codes.some(permitted))
        el.toggleAttribute('data-' + name + '-denied', !granted)
      }, { flush: 'sync' })
      watchers.set(el, { value, stop })
    },
    updated(el, binding) {
      const watcher = watchers.get(el)
      if (watcher) watcher.value.value = binding.value
    },
    beforeUnmount(el) {
      watchers.get(el)?.stop()
      watchers.delete(el)
    },
  }
}

export function registerAccessDirectives(app: App, pinia: Pinia) {
  const session = useSessionStore(pinia)
  app.directive('auth', accessDirective('auth', session.allowed))
  app.directive('role', accessDirective('role', session.hasRole))
}

declare module 'vue' {
  interface GlobalDirectives {
    vAuth: AccessDirective
    vRole: AccessDirective
  }
}
