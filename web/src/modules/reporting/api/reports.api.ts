/** 接口 --> 平台登记的数据集、企业报表配置、查询和受控导出。 */
import { request } from '../../../utils/apiClient'
import type { BusinessOperations } from '../../../types/businessApi.generated'

/** 服务端写入时校验必填字段，并保证数据集与结果中的字段编码及列标题。 */
export type ReportLimits = BusinessOperations['reportLimits']['response']
export const getReportLimits = (signal?: AbortSignal) => request<ReportLimits>('/reports/limits', { signal })

type DatasetResponse = Required<BusinessOperations['tenantDatasets']['response'][number]>
type FieldResponse = DatasetResponse['dimensions'][number]
export type ReportField = Required<Pick<FieldResponse, 'key' | 'label'>> & Pick<FieldResponse, 'options'>
export type ReportDataset = Omit<DatasetResponse, 'dimensions' | 'metrics' | 'filters'> & {
  dimensions: ReportField[]; metrics: ReportField[]; filters: ReportField[]
}
type ReportBody = Required<BusinessOperations['createReport']['body']>
export type ReportInput = Omit<ReportBody, 'sort'> & { sort?: { key: string; direction: 'ASC' | 'DESC' } | null }
export type ReportDefinition = ReportInput & Required<Pick<BusinessOperations['getReport']['response'], 'id'>>
export type ReportResult = Omit<Required<BusinessOperations['queryReport']['response']>, 'columns'> & { columns: ReportField[] }

/** 租户详情可按企业标识查询该企业的数据集授权。 */
export const listPlatformDatasets = (tenantId?: string) => request<ReportDataset[]>('/report-datasets', { query: { tenantId } })
/** 启停数据集或更新其显示名称，具体字段由业务模块声明。 */
export const savePlatformDataset = (key: BusinessOperations['updateDataset']['path']['key'], body: Required<BusinessOperations['updateDataset']['body']>) => request(`/report-datasets/${encodeURIComponent(key)}`, { method: 'PUT', body })
/** 每次仅变更指定企业对该数据集的访问权。 */
export const setDatasetGrant = (key: string, tenantId: string, enabled: boolean) => request(`/report-datasets/${encodeURIComponent(key)}/grants/${encodeURIComponent(tenantId)}`, { method: 'PUT', body: { enabled } })
/** 只读取已获授权且当前账号可查询的数据集。 */
export const listTenantDatasets = () => request<ReportDataset[]>('/report-datasets')
/** 读取当前账号在其数据范围内可见的报表。 */
export const listReports = () => request<ReportDefinition[]>('/reports')
/** 菜单直达只读取目标报表，服务端按当前数据集授权判定。 */
export const getReport = (id: string) => request<ReportDefinition>('/reports/' + encodeURIComponent(id))
/** 创建或更新声明式报表配置。 */
export const saveReport = (body: ReportInput, id?: string) => request<ReportDefinition>(id ? `/reports/${encodeURIComponent(id)}` : '/reports', { method: id ? 'PUT' : 'POST', body })
/** 删除指定报表配置。 */
export const deleteReport = (id: string) => request<void>(`/reports/${encodeURIComponent(id)}`, { method: 'DELETE' })
/** 对已存配置按查询筛选取一页聚合结果。 */
export const queryReport = (id: string, body: Required<BusinessOperations['queryReport']['body']>) =>
  request<ReportResult>(`/reports/${encodeURIComponent(id)}/query`, { method: 'POST', body })
/** 导出与当前筛选一致的报表，服务端重新判定导出和查询范围。 */
export const exportReport = (id: string, filters: Record<string, string>) => request<BusinessOperations['exportReport']['response']>(`/reports/${encodeURIComponent(id)}/export`, { blob: true, includeEmptyQuery: true,
    query: Object.fromEntries(Object.entries(filters).map(([key, value]) => [`filters[${key}]`, value])) })
