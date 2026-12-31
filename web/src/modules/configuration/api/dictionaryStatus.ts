import { collectPaginatedItems, request, type Row } from '../../../utils/apiClient'
import { queryClient, queryScope } from '../../../utils/queryClient'
import type { DictType } from '../../../types/v1.generated'
import { payload, builtin, hasDirectoryId, isEnumDictionary, writable } from '../../organization/model/resources'
import { localeState, t } from '../composables/messageStore'
import type { useSessionStore } from '../../tenancy/composables/sessionStore'

type Session = ReturnType<typeof useSessionStore>

export function canMaintainOptions(session: Session, code: string) {
  if (!code || !session.tenant || !session.allowed('dict.manage')) return false
  const entries = Object.hasOwn(session.dicts, code) ? session.dicts[code] : []
  return !entries.some(item => isEnumDictionary(item) || (!session.isSystem && item.isTenant === 'N'))
}

// 即使选项为空也能按编码精确定位类型。仅在有权限的下拉展开时按需查询。
export function findDictionaryType(session: Session, code: string) {
  return queryClient.fetchQuery({
    queryKey: ['dictionary-type', queryScope.value, session.tenant?.id, localeState.code, code],
    staleTime: 30_000,
    queryFn: async ({signal}) => {
      const types = await collectPaginatedItems<DictType>((page, pageSize) =>
        request('/dict-types', { signal, query: { keyword:code, status:1, page, pageSize } }), undefined, session.pagination.maxSize)
      return types.find(type => type.code === code && hasDirectoryId(type.id) && type.status !== 2) ?? null
    },
  })
}

export function toggleDictionary(session: Session, row: Row, dictionary?: Row) {
  return updateDictionary(session, row, dictionary, { status:row.status === 1 ? 2 : 1 })
}

export function setDictionaryDefault(session: Session, row: Row, dictionary: Row) {
  return updateDictionary(session, row, dictionary, { isDefault:true })
}

// PUT replaces a whole record. Fetch untranslated values and keep the version the user saw.
async function updateDictionary(session: Session, row: Row, dictionary: Row | undefined, change: { status:number } | { isDefault:true }) {
  const resource = dictionary ? 'dict-items' : 'dict-types'
  const path = '/' + resource + '/' + row.id
  const epoch = session.epoch
  const detail = await request<Row>(path)
  if (session.epoch !== epoch || detail.id !== row.id || !writable(session, resource, detail, dictionary) ||
      (!dictionary && builtin(detail)) || (dictionary && detail.dictTypeId !== dictionary.id)) {
    throw new Error(t('workspace.denied'))
  }
  if ((dictionary && row.ownerScope && detail.ownerScope !== row.ownerScope) ||
      ('isDefault' in change && (detail.status !== 1 || detail.isDefault))) {
    throw new Error(t('error.VERSION_CONFLICT'))
  }
  const body = payload(resource, { ...detail, ...change }, { version:row.version ?? detail.version }, dictionary)
  if (dictionary) body.ownerScope = session.isSystem ? 'SYSTEM' : 'TENANT'
  await request(path, { method:'PUT', body })
}
