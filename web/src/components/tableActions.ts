import {
  ApiIcon, BrowseIcon, CalendarIcon, CheckCircleIcon, CheckDoubleIcon, CloseCircleIcon, DeleteIcon,
  DownloadIcon, EditIcon, FileCopyIcon, HistoryIcon, KeyIcon, LinkIcon, LockOffIcon, LogoutIcon,
  PauseCircleIcon, PlayCircleIcon, PrintIcon, RefreshIcon, RollbackIcon, SearchIcon, SendIcon,
  SettingIcon, ShareIcon, SwapIcon, TaskIcon, TimeIcon, UserIcon, ViewModuleIcon, AddIcon,
} from 'tdesign-icons-vue-next'
import { ref, useId } from 'vue'
import type { TooltipProps } from 'tdesign-vue-next'

export const tableActionTooltip = {
  placement: 'top', delay: 150, duration: 0, destroyOnClose: true,
  overlayClassName: 'table-action-hint', popperOptions: { strategy: 'fixed' },
} satisfies TooltipProps

/** 点击后连同尚未到期的悬停提示一起关闭，直到指针再次进入操作区。 */
export function useTableActionTooltip() {
  const visible = ref(false)
  const overlayInnerClassName = 'action-hint-' + useId()
  const popup = () => document.getElementsByClassName(overlayInnerClassName)[0]?.closest<HTMLElement>('.table-action-hint')
  let dismissed = false
  function dismiss(event: Event) {
    dismissed = true
    visible.value = false
    // Vue 在下一次更新才卸载浮层。先同步隐藏当前操作的 Teleport，避免合成帧残留。
    const overlay = popup()
    if (overlay) overlay.hidden = true
    const focused = document.activeElement
    if (focused instanceof HTMLElement && event.currentTarget instanceof Element && event.currentTarget.contains(focused)) focused.blur()
  }
  return {
    visible, overlayInnerClassName,
    onVisibleChange: (show: boolean) => {
      visible.value = show && !dismissed
      if (visible.value) popup()?.removeAttribute('hidden')
    },
    triggerEvents: {
      onPointerenter: () => { dismissed = false },
      onPointerdownCapture: dismiss,
      onClickCapture: dismiss,
    },
  }
}

export const tableIcons = {
  edit: EditIcon, delete: DeleteIcon, detail: BrowseIcon, preview: BrowseIcon, add: AddIcon, clone: FileCopyIcon,
  restore: RollbackIcon, history: HistoryIcon, download: DownloadIcon, enable: CheckCircleIcon,
  disable: CloseCircleIcon, bundle: ViewModuleIcon, keys: KeyIcon, assign: UserIcon, end: LogoutIcon,
  merge: ShareIcon, transfer: SwapIcon, run: PlayCircleIcon, retry: RefreshIcon, schedule: TimeIcon,
  publish: SendIcon, print: PrintIcon, sync: RefreshIcon, grant: SettingIcon, unlock: LockOffIcon,
  renew: CalendarIcon, search: SearchIcon, pause: PauseCircleIcon,
  test: ApiIcon, send: SendIcon, rotate: RefreshIcon, trace: LinkIcon, read: CheckDoubleIcon,
  receipts: TaskIcon, revoke: CloseCircleIcon, retire: CloseCircleIcon,
}
export type TableAction = keyof typeof tableIcons
export function isDanger(action: TableAction) {
  return ['delete', 'end', 'revoke', 'retire', 'disable'].includes(action)
}
