import {
  CircleCheck, CircleClose, Clock, Collection, Calendar, Connection, CopyDocument, DocumentChecked, Delete, Download,
  EditPen, Key, Link, Tickets, Plus, Printer, Promotion, Refresh, RefreshLeft, RefreshRight,
  Search, Setting, Share, Switch, SwitchButton, Timer, Unlock, User, VideoPause,
  VideoPlay, View,
} from '@element-plus/icons-vue'

export const tableActionTooltip = {
  placement:'top', transition:'el-zoom-in-top', showAfter:150, hideAfter:0, enterable:false, popperClass:'table-action-hint',
} as const

export const tableIcons = {
  edit: EditPen, delete: Delete, detail: View, preview: View, add: Plus, clone: CopyDocument,
  restore: RefreshLeft, history: Clock, download: Download, enable: CircleCheck,
  disable: CircleClose, bundle: Collection, keys: Key, assign: User, end: SwitchButton,
  merge: Share, transfer: Switch, run: VideoPlay, retry: RefreshRight, schedule: Timer,
  publish: Promotion, print: Printer, sync: Refresh, grant: Setting, unlock: Unlock,
  renew: Calendar, search: Search, pause: VideoPause,
  test: Connection, send: Promotion, rotate: RefreshRight, trace: Link, read: DocumentChecked, receipts: Tickets, revoke: CircleClose, retire: CircleClose,
}
export type TableAction = keyof typeof tableIcons
export function isDanger(action: TableAction) {
  return ['delete', 'end', 'revoke', 'retire', 'disable'].includes(action)
}
