/** 类型 --> 平台与企业入口使用的 API 身份域、分页响应和错误结构。 */

/** 待迁移模块的显示域。 */
export type Realm = 'p' | 't'

/** 公共主键从 HTTP 响应到表单维持十进制文本，避免浏览器失去长整型精度。 */
type PublicId = string

/** 后端详情授权可见的归属与生命周期字段。 */
export interface RecordAudit {
  tenantId?: PublicId | null
  orgId?: PublicId | null
  createdAt?: string
  createdByType?: string
  createdById?: PublicId | null
  updatedAt?: string
  updatedByType?: string
  updatedById?: PublicId | null
  isDeleted?: boolean
  deletedAt?: string
  deletedByType?: string
  deletedById?: PublicId | null
}

/** 接收后端按菜单定义的可展示字段，读取前由页面确认具体结构。 */
export type Row = Record<string, any>

/** 读取列表时同时返回相同权限范围下的总数，以及实际使用的页码。 */
export interface PageResponse<T> {
  items: T[]
  total: number
  page: number
  pageSize: number
}

/** 服务端统一返回机器可读错误码、用户消息和可用于对照日志的请求 ID。 */
export interface ApiErrorBody {
  code?: string
  message?: string
  traceId?: string
  requestId?: string
  retryAfter?: number | string
  details?: Row
}
