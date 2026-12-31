import type { OaDefinitionInput } from '../../../types/v1.generated'
import { t } from '../../configuration/composables/messageStore'
import { bindingModes } from './policies'

// JSON 交换只包含可移植的定义字段。回调配置、密钥和并发版本不属于导入导出协议。
export function portableDefinition(row:OaDefinitionInput):OaDefinitionInput {
  const { code,name,status,category,nodes,bindingMode,formId,businessType,detailRoute,remark,printTemplateId }=row
  return {code,name,status,category,nodes,bindingMode,remark,printTemplateId,
    ...(bindingMode==='CUSTOM_ROUTE' ? {businessType,detailRoute} : {formId})}
}

export function readDefinition(text:string):OaDefinitionInput {
  const invalid=()=>new Error(t('error.OA_TRANSFER_INVALID'))
  let row:OaDefinitionInput
  try { row=JSON.parse(text.replace(/^\uFEFF/,'')) }
  catch { throw invalid() }
  if (!row || row.webhook!=null || row.version!=null || !Array.isArray(row.nodes) || !row.nodes.length ||
    !bindingModes.some(v=>v===row.bindingMode) || ![row.code,row.name,row.category].every(v=>typeof v==='string' && v.trim()) ||
    !Number.isInteger(row.status) || text.length>1_100_000) throw invalid()
  return portableDefinition(row)
}
