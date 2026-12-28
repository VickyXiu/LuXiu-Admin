import type * as V1 from '../../types/v1.generated'

export const buckets = ['EXPIRING_7D', 'EXPIRING_30D', 'EXPIRED', 'UPDATED_TODAY'] as const
export type Bucket = typeof buckets[number]
export const isBucket = (s: unknown): s is Bucket => buckets.some(bucket => bucket === s)

export const categories = ['NOTICE','APPROVAL','TENANT_EXPIRY','SECURITY','SYSTEM']
export const noticeInbox = '/messages?category=NOTICE'
// 消息中心同时接受通知策略类型与审批收件箱类型。
export const businesses = [
  'NOTICE_APPROVAL', 'NOTICE_PUBLISH', 'NOTICE_RECEIPT', 'TENANT_EXPIRY', 'SYSTEM_ALERT',
  'OA_APPROVAL', 'OA_CC', 'OA_RETURN', 'OA_FINISHED', 'OA_REMINDER',
] as const
export const deliveries = ['PENDING', 'SENT', 'READ', 'CLOSED', 'ATTENTION'] as const
export type Business = typeof businesses[number]
// OpenAPI 将响应属性标为可选，只收紧契约保证返回的字段。
type Fields<T, K extends keyof T = keyof T> = { [P in K]-?: NonNullable<T[P]> }
export type Pending = Fields<V1.PendingSummary,'total'> & {
  groups: (Fields<V1.TodoGroup> & { businessType: Business })[]
}
export type Shortcut = Fields<V1.Shortcut, 'code'|'routePath'|'title'> & Pick<V1.Shortcut,'titleKey'|'icon'>
export type Expiry = Fields<V1.ExpirySummary>
export interface Summary extends Pick<V1.WorkSummary,
  'statistics' | 'unread' | 'activityTrend' | 'taskHealth' | 'tenantPackage' | 'quickReports'> {
  identity: Fields<V1.WorkIdentity>
  shortcuts: Shortcut[]
  todos: Pending & { items: Fields<V1.TodoItem>[] }
  tenantExpiry?: Expiry | null
  alerts: Fields<V1.Alert>[]
  recentNotices: (Fields<V1.RecentNotice, 'id'|'title'|'priority'|'confirmed'|'receiptMode'> & { publishedAt?: string })[]
}
export type Notification = Fields<V1.Notification, 'id'|'title'|'createdAt'|'businessType'|'businessClosed'> &
  Pick<V1.Notification,'summary'|'readAt'|'targetPath'|'category'> & { deliveryState: typeof deliveries[number] }
export const statuses = ['DRAFT','APPROVED','SCHEDULED','PUBLISHED','RECONFIRM','WITHDRAWN'] as const
export type Attachment = Fields<V1.FileObject | V1.NoticeAttachment,'id'|'originalName'|'sizeBytes'> &
  Pick<V1.NoticeAttachment,'canPreview'|'contentType'|'sortNo'> & Pick<V1.FileObject,'bizType'|'createdBy'>
export type Draft = Fields<Omit<V1.NoticeInput, 'version'|'contentVersion'|'contentFormat'|'attachmentFileIds'>> & Pick<V1.NoticeInput,'attachmentFileIds'>
export const actionLabels = {
  edit: 'common.edit', delete: 'notice.deleteDraft', approve: 'notice.approve', publish: 'notice.publishNow',
  schedule: 'notice.schedule', cancelSchedule: 'notice.cancelSchedule', withdraw: 'notice.withdraw',
  confirmReceipt: 'notice.confirmReceipt', viewReceipts: 'notice.viewReceipts',
}
export type Action = keyof typeof actionLabels
export type Counts = Fields<V1.ReceiptPage,'confirmedCount'> & Pick<V1.ReceiptPage, 'expectedReceiptCount'>
export type Notice = Draft & Fields<V1.Notice,'contentFormat'|'publishMode'|'receiptMode'> & Counts & Pick<V1.Notice,'read'|'readAt'|'readCount'|'unreadCount'> & Fields<V1.Notice, 'id'|'version'|'contentVersion'|'confirmed'|'updatedAt'> & {
  attachments?: Attachment[]
  status: typeof statuses[number]; availableActions: Action[]
  confirmedAt?: string; publishedAt?: string; scheduledAt?: string; approvedByName?: string; approvedAt?: string; createdByName?: string; createdByType?: string
}
export interface Audience {
  orgs: Fields<V1.AudienceOrg>[]
  roles: Fields<V1.Option>[]
  users: Fields<V1.AudienceUser>[]
}

export function receiptRate({ confirmedCount, expectedReceiptCount }: Counts) {
  if (expectedReceiptCount == null || expectedReceiptCount <= 0) return
  return Math.round(confirmedCount * 1000 / expectedReceiptCount) / 10
}

export function unread(row: Notification) {
  return !row.readAt && ['PENDING','SENT','ATTENTION'].includes(row.deliveryState)
}

export function noticeId(value: unknown): value is string {
  return typeof value === 'string' && /^[1-9]\d{0,18}$/.test(value) && BigInt(value) <= 9223372036854775807n
}

export function extractNoticeId(path: unknown) {
  if (typeof path !== 'string') return
  const legacy = /^\/notices\/(?:(?:manage|mine)\/)?(\d+)$/.exec(path)
  const linked = /^\/notices(?:\/mine)?\?detail=(\d+)$/.exec(path)
  const message = /^\/messages\?category=NOTICE&detail=(\d+)$/.exec(path)
  const id = legacy?.[1] ?? linked?.[1] ?? message?.[1]
  return noticeId(id) ? id : undefined
}

// Only literal business routes are accepted. No arbitrary router query, fragment or URL decoding.
export function safeTarget(path: unknown): string | undefined {
  if (typeof path !== 'string' || /[\s\\#]/.test(path)) return
  if (['/home','/messages','/notices','/notices/mine','/tenants','/users','/oa/tasks','/oa/instances'].includes(path)) return path
  const approval = /^\/oa\/(?:tasks\?(?:taskId|ccId)|instances\?detail)=(\d+)$/.exec(path)
  if (approval && noticeId(approval[1])) return path
  const message = /^\/messages\?category=([A-Z_]+)(?:&detail=(\d+))?$/.exec(path)
  if (message && categories.includes(message[1]) && (!message[2] || noticeId(message[2]))) return path
  const detail = /^\/(?:users|tenants)\?detail=([1-9]\d{0,18})$/.exec(path)
  if (detail && BigInt(detail[1]) <= 9223372036854775807n) return path
  if (extractNoticeId(path)) return path
  const match = /^\/tenants\?expiryBucket=([A-Z0-9_]+)$/.exec(path)
  if (isBucket(match?.[1])) return path
}

export function resolveNotificationAction(row: Pick<Notification, 'businessType' | 'targetPath'>) {
  const path = safeTarget(row.targetPath)
  if (!path || path === '/messages' || path === noticeInbox || path === '/notices/mine') return
  const id = extractNoticeId(path)
  if (id) {
    if (path.startsWith(noticeInbox) || path.startsWith('/notices/mine') || (row.businessType === 'NOTICE_RECEIPT' && path === '/notices/' + id)) {
      return { kind:'notice-dialog', id } as const
    }
    if (row.businessType === 'NOTICE_APPROVAL' || row.businessType === 'NOTICE_PUBLISH') {
      return { kind:'route', path:'/notices?detail=' + id } as const
    }
  }
  return { kind:'route', path } as const
}

export const handlers: Record<Business, string> = {
  NOTICE_APPROVAL: '/notices', NOTICE_PUBLISH: '/notices', NOTICE_RECEIPT: noticeInbox,
  TENANT_EXPIRY: '/tenants', SYSTEM_ALERT: '/messages',
  OA_APPROVAL: '/oa/tasks', OA_CC: '/oa/tasks', OA_RETURN: '/oa/instances', OA_FINISHED: '/oa/instances', OA_REMINDER: '/oa/tasks',
}
export function groupPath(group: Pending['groups'][number]) {
  if (group.businessType === 'NOTICE_RECEIPT') return noticeInbox
  return safeTarget(group.targetPath) ?? safeTarget(handlers[group.businessType]) ?? '/home'
}
export function command(action: Exclude<Action,'edit'|'viewReceipts'>, row: Notice, scheduledAt?: string) {
  const path = '/notices/' + row.id
  if (action === 'delete') return { path, method: 'DELETE' as const }
  const suffix = action === 'cancelSchedule' ? 'cancel-schedule' : action === 'confirmReceipt' ? 'confirm-receipt' : action
  const body = action === 'confirmReceipt' ? undefined : {
    version: row.version,
    ...(['approve','publish','schedule'].includes(action) && { contentVersion: row.contentVersion }),
    ...(action === 'schedule' && { scheduledAt }),
  }
  return { path: path + '/' + suffix, method: 'POST' as const, body }
}
