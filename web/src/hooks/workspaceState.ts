import { inject, onBeforeUnmount, type InjectionKey, type Ref } from 'vue'
import type { ListSearchState } from '../modules/tenancy/composables/sessionStore'

export interface EditGuard {
  dirty: () => boolean
  pending: () => boolean
  delivering?: () => boolean
}

export interface PageState {
  dialog?: {
    footer?: Ref<HTMLElement | undefined>
    setTitle: (title: string) => void
    visit: (target: string) => Promise<void>
  }
  guards: Set<EditGuard>
  searches: Record<string, ListSearchState>
  replaceQuery?: (values: Record<string, string | undefined>) => Promise<void>
  confirmOthers?: () => Promise<boolean>
  invalidate: (...paths: string[]) => void
  finish: (target: string, saved: boolean) => Promise<void>
}

export const pageStateKey: InjectionKey<PageState> = Symbol('workspace-page')
export const tableStripeKey: InjectionKey<Readonly<Ref<boolean>>> = Symbol('table-stripe')

/** 由当前标签拥有的待保存信息。离开独立页时仍交由原路由守卫处理。 */
export function usePageGuard(dirty: () => boolean, pending: () => boolean, delivering?: () => boolean) {
  const owner = inject(pageStateKey, null)
  const guard = { dirty, pending, delivering }
  owner?.guards.add(guard)
  onBeforeUnmount(() => owner?.guards.delete(guard))
  return owner
}
