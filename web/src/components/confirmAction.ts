import { h } from 'vue'
import { CheckIcon, CloseIcon } from 'tdesign-icons-vue-next'
import { DialogPlugin } from 'tdesign-vue-next'
import { t } from '../modules/configuration/composables/localeStore'

export function confirmAction(body:string, header:string, confirmBtn:string, cancelBtn = t('common.cancel')) {
  return new Promise<void>((resolve,reject) => {
    const dialog = DialogPlugin.confirm({
      header, body, theme: 'warning',
      confirmBtn: { content: confirmBtn, icon: () => h(CheckIcon) },
      cancelBtn: { content: cancelBtn, icon: () => h(CloseIcon), variant: 'outline' },
      onConfirm: () => { dialog.destroy(); resolve() },
      onClose: () => { dialog.destroy(); reject('cancel') },
    })
  })
}
