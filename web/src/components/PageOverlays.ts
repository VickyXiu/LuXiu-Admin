import { defineComponent, h, inject, onActivated, onDeactivated, provide, ref, type Component } from 'vue'
import { ElDialog } from 'element-plus'
import { pageStateKey } from '../hooks/workspaceState'

const insideDialog = Symbol('inside-page-dialog')

/**
 * KeepAlive 只缓存业务表单和其草稿。离开页签时销毁遮罩、焦点陷阱及挂在 body 上的子浮层，
 * 返回时按业务组件的 open 值还原。非工作区仍沿用 Element 自身的滚动锁。
 */
export const PageDialog = defineComponent({
  name: 'PageDialog',
  inheritAttrs: false,
  setup(_, { attrs, slots }) {
    const page = inject(pageStateKey, null)
    const active = ref(true)
    onDeactivated(() => { active.value = false })
    onActivated(() => { active.value = true })
    const nested = inject(insideDialog, false)
    provide(insideDialog, true)
    return () => {
      if (!active.value) return null
      if (!page) return h(ElDialog as Component, attrs, slots)
      const open = attrs.modelValue ?? attrs['model-value']
      const lock = attrs.lockScroll ?? attrs['lock-scroll']
      const modalClass = attrs.modalClass ?? attrs['modal-class']
      return h(ElDialog as Component, {
        // 详情内的二级对话框独立于外层可滚动区域及层叠上下文。
        appendToBody: nested || !!page.dialog,
        ...attrs,
        // 以挂载在文档内的实际遮罩决定滚动锁，快速切换时不受上一页延时解锁的影响。
        lockScroll: false,
        modalClass: open && lock !== false ? [modalClass, 'workspace-overlay-open'].filter(Boolean).join(' ') : modalClass,
      }, slots)
    }
  },
}) as unknown as typeof ElDialog
