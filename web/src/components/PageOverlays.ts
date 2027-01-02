import { defineComponent, h, inject, normalizeClass, onActivated, onDeactivated, ref, useId, type PropType } from 'vue'
import { Button, Dialog, Loading } from 'tdesign-vue-next'
import { CloseIcon } from 'tdesign-icons-vue-next'
import { pageStateKey } from '../hooks/workspaceState'
import { t } from '../modules/configuration/composables/localeStore'

/** TDesign 保留已关闭的弹窗和遮罩，v-show 隐藏的是外层容器。 */
export function hasOpenModal() {
  const candidates = document.querySelectorAll('dialog[open], [aria-modal="true"], .t-dialog__ctx > .t-dialog__mask:not(.t-is-hidden), .t-drawer--open:not(.t-drawer--without-mask)')
  return Array.from(candidates).some(node => !node.closest('[hidden], [aria-hidden="true"], [style*="display: none"]'))
}

/** 页签停用时卸载弹层，草稿仍由所属页面保管。所有关闭请求必须先通过页面的保存保护。 */
export const PageDialog = defineComponent({
  name: 'PageDialog',
  inheritAttrs: false,
  props: {
    modelValue: Boolean,
    preparing: Boolean,
    title: String,
    width: [String, Number],
    showClose: { type: Boolean, default: true },
    closeOnClickModal: { type: Boolean, default: true },
    closeOnPressEscape: { type: Boolean, default: true },
    beforeClose: Function as PropType<(done: () => void) => unknown>,
    destroyOnClose: Boolean,
    alignCenter: Boolean,
    appendToBody: Boolean,
    lockScroll: { type: Boolean, default: true },
    modalClass: String,
  },
  emits: ['update:modelValue', 'close', 'closed', 'opened'],
  setup(props, { attrs, slots, emit }) {
    const page = inject(pageStateKey, null)
    const active = ref(true)
    const titleId = useId()
    onDeactivated(() => { active.value = false })
    onActivated(() => { active.value = true })
    function close() {
      const done = () => {
        emit('update:modelValue', false)
        emit('close')
      }
      if (props.beforeClose) props.beforeClose(done)
      else done()
    }
    return () => {
      if (!active.value) return null
      // 异步表单先准备数据，避免居中弹窗按加载文字和完整表单先后定位两次。
      if (props.preparing) return props.modelValue
        ? h(Loading, { fullscreen: true, delay: 200, preventScrollThrough: false, text: t('common.loading') })
        : null
      const { class: dialogClass, ...rest } = attrs
      return h(Dialog, {
        ...rest,
        class: [props.modalClass, { 'workspace-overlay-open': page && props.modelValue && props.lockScroll }],
        dialogClassName: normalizeClass(['page-dialog', dialogClass]),
        visible: props.modelValue,
        width: props.width,
        placement: 'center',
        attach: 'body',
        destroyOnClose: props.destroyOnClose,
        preventScrollThrough: !page && props.lockScroll,
        header: slots.header ? true : props.title || false,
        footer: !!slots.footer,
        closeBtn: props.showClose,
        closeOnEscKeydown: props.closeOnPressEscape,
        closeOnOverlayClick: props.closeOnClickModal,
        onClose: close,
        onClosed: () => emit('closed'),
        onOpened: () => emit('opened'),
      }, {
        ...slots,
        ...(slots.header && { header: () => slots.header!({ titleId, titleClass: 'page-dialog-title', close }) }),
        closeBtn: () => h(Button, {
          variant: 'text', theme: 'default', class: 'icon-button page-dialog-close', 'aria-label': t('common.close'),
        }, { icon: () => h(CloseIcon) }),
      })
    }
  },
})
