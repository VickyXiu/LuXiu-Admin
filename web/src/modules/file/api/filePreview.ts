/** 预览 --> 只向浏览器展示允许解码的图片、纯文本或 PDF，调用方负责归还对象 URL。 */
import { t } from '../../configuration/composables/localeStore'
import { request } from '../../../utils/apiClient'
import type { BusinessOperations } from '../../../types/businessApi.generated'

const imageTypes = new Set(['image/png', 'image/jpeg', 'image/gif', 'image/webp', 'image/bmp', 'image/avif'])

function mime(type: string) {
  return type.split(';')[0].trim().toLowerCase()
}

/** 浏览器可处理的非交互格式与服务端白名单取交集。旧版接口缺字段时仍检查格式。 */
function previewFormat(value: string, allowed?: readonly string[]) {
  const type = mime(value)
  if (allowed !== undefined && (!Array.isArray(allowed) || !allowed.some(item => typeof item === 'string' && mime(item) === type))) return
  if (imageTypes.has(type)) return 'image'
  if (type === 'text/plain') return 'text'
  if (type === 'application/pdf') return 'pdf'
}

export function canPreviewFile(file: { mediaType?: string; canPreview?: boolean }, allowed?: readonly string[]) {
  return file.canPreview === true && !!previewFormat(file.mediaType ?? '', allowed)
}

/** 实际响应也要独立校验，不能只信任列表中声明的媒体类型。 */
export function previewType(blob: Blob, allowed?: readonly string[]) {
  const format = previewFormat(blob.type, allowed)
  if (!format) throw new Error(t('files.unsupportedPreview'))
  return format
}

/** 从已授权文件接口取得预览响应。 */
export function getFilePreview(id: string) {
  return request<BusinessOperations['filePreview']['response']>(`/files/${encodeURIComponent(id)}/preview`, { blob: true })
}

/** 公告附件通过所属公告资源验证引用关系。 */
export function getNoticePreview(id: string, fileId: string, inbox: boolean) {
  const prefix = inbox ? '/inbox/notices' : '/notices'
  return request<BusinessOperations['managedAttachmentPreview']['response'] | BusinessOperations['receivedAttachmentPreview']['response']>(
    `${prefix}/${encodeURIComponent(id)}/attachments/${encodeURIComponent(fileId)}/preview`, { blob: true },
  )
}
