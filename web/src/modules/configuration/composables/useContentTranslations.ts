import { computed, reactive, ref, shallowRef } from 'vue'
import { collectPaginatedItems, displayError, request, type Row } from '../../../utils/apiClient'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { activeLanguages, type Language } from './activeLanguagesStore'
import type { TranslationBatch } from '../../../types/v1.generated'
import { t } from './messageStore'

const fields: Record<string,string> = {
  menus:'title', 'dict-types':'name', 'dict-items':'label',
}

export function useContentTranslations(resource: string) {
  const session = useSessionStore()
  const source = shallowRef<Row>({})
  const field = fields[resource]
  const enterprise = computed(() => !session.isSystem && (resource === 'menus' || resource === 'dict-items' ||
    resource === 'dict-types' && (!source.value.id ||
      source.value.ownerScope === 'TENANT' && source.value.tenantId === session.tenant?.id)))
  const allowed = computed(() => !!field && session.allowed(enterprise.value
    ? resource === 'menus' ? 'menus.manage' : 'dict.manage'
    : 'languages.manage'))
  const languages = shallowRef<Language[]>([])
  const original = shallowRef<Record<string,string>>({})
  const values = ref<Record<string,string>>({})
  const loading = ref(false)
  const failure = ref('')
  const saved = shallowRef<Row>()
  const changes = computed(() => languages.value.flatMap(({code}) => {
    const content = (values.value[code] ?? '').trim()
    return content === (original.value[code] ?? '') ? [] : [{ langCode:code, content }]
  }))
  function target(row:Row) {
    const entityName = resource === 'dict-types' ? 'SysDictType' : resource === 'dict-items'
      ? 'SysDictData' : 'SysMenu'
    return { entityName, fieldName:field, entityId:String(row.id) }
  }

  let revision = 0
  function reset(row:Row) {
    revision++
    source.value = row
    saved.value = undefined
    failure.value = ''
    languages.value = []
    original.value = {}
    values.value = {}
    loading.value = false
  }
  async function load() {
    if (!allowed.value || loading.value || languages.value.length) return
    const row = source.value
    const current = revision
    failure.value = ''
    loading.value = true
    try {
      const query = target(row)
      const [options, texts] = await Promise.all([
        enterprise.value ? activeLanguages.value : collectPaginatedItems<Language & {active?:boolean}>(
          (page,pageSize) => request('/languages',{query:{page,pageSize}}),undefined,session.pagination.maxSize)
          .then(list => list.filter(item => item.active !== false)),
        !row.id ? [] : enterprise.value ? request<Row[]>('/content-translations',{query}) :
          collectPaginatedItems<Row>((page,pageSize) => request('/lang-texts',{query:{...query,page,pageSize}}),
            undefined,session.pagination.maxSize),
      ])
      if (current !== revision) return
      languages.value = options
      original.value = Object.fromEntries(texts.map(item => [item.langCode,item.content ?? '']))
      values.value = { ...original.value }
    } catch (e) {
      if (current === revision) failure.value = displayError(e as Error)
    } finally {
      if (current === revision) loading.value = false
    }
  }

  async function save(row:Row) {
    if (!changes.value.length) return
    if (!allowed.value) throw new Error(t('workspace.denied'))
    if (!row.id) throw new Error(t('client.failed'))
    const body:TranslationBatch = { ...target(row), translations:changes.value }
    await request(enterprise.value ? '/content-translations' : '/lang-texts/batch',{method:'PUT',body})
    original.value = { ...values.value }
  }

  // 两次写入不具备事务性。译文写入失败时保留原记录 ID，重试只提交译文。
  async function persist(write:()=>Promise<Row>) {
    const record = saved.value ?? (await write() ?? {})
    if (changes.value.length) {
      saved.value = record
      await save({ ...source.value, ...record })
    }
    return record
  }

  return reactive({ field, allowed, loading, failure, languages, values, saved,
    dirty:computed(() => changes.value.length > 0), reset, load, persist })
}
