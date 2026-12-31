import { computed, ref, shallowRef, watch, type Ref } from 'vue'
import type { FormField } from '../../../components/formRules'
import { collectPaginatedItems, displayError, request, type Row } from '../../../utils/apiClient'
import type { TranslationMenuOption } from '../../../types/v1.generated'
import { relationName } from '../../../utils/displayFormatters'
import { flatten, menuHierarchy } from '../../organization/model/resources'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { dictionaryChoices, localeState, t } from './messageStore'

// 仅描述目标与字段的关联关系，可选目标和顺序由工作区字典决定。
const targetFields: Record<string, string> = { SysMenu:'title', SysDictType:'name', SysDictData:'label', SysErrorCode:'' }
const preset = (name: string) => Object.hasOwn(targetFields, name) ? { value:name, field:targetFields[name] } : undefined
export const translationOptions = (includeCustom = false) => dictionaryChoices(useSessionStore().dicts.translation_target)
  .filter(item => preset(item.value) || (includeCustom && item.value === 'custom'))
export const translationLabel = (name: string) => translationOptions(true).find(item => item.value === name)?.label
  ?? (preset(name) ? '—' : t('translation.custom'))

type Choice = { value: string; label: string }
function retain(options: Choice[], value?: string, label = '—') {
  return !value || options.some(item => item.value === value) ? options : [{ value, label, disabled:true }, ...options]
}

export function useTranslationTargets(form: Ref<Row>) {
  const session = useSessionStore()
  const groups = shallowRef<Choice[]>([])
  const targets = shallowRef<Choice[]>([])
  const loading = ref(false)
  const failure = ref('')
  const retry = ref(0)
  const kind = computed(() => form.value.translationType)
  const group = computed(() => form.value.dictTypeId)
  const selected = computed(() => preset(kind.value))
  const canReadDicts = computed(() => ['dict.manage','dict.view'].some(code => session.allowed(code)))
  const allowed = computed(() => {
    if (kind.value === 'SysErrorCode' || kind.value === 'SysMenu') return session.allowed('languages.manage')
    return canReadDicts.value
  })
  const savedCustomId = ref<string>()

  // 下拉联动只影响当前草稿。已有记录的类型和目标在打开前恢复，避免误报未保存。
  async function prepare(draft: Row) {
    const type = preset(draft.entityName)
    draft.translationType = type?.value ?? 'custom'
    draft.entityId = draft.entityId == null ? undefined : String(draft.entityId)
    savedCustomId.value = !type && /^\d{15,}$/.test(draft.entityId) ? draft.entityId : undefined
    if (type?.value !== 'SysDictData' || !canReadDicts.value) return
    try {
      const item = await request('/dict-items/' + encodeURIComponent(draft.entityId))
      if (item.dictTypeId) draft.dictTypeId = item.dictTypeId
    } catch {
      // 旧记录可能已经失去对应项。保持原 ID 直到用户明确重新指定。
    }
  }

  watch([form, group], ([draft], [previous]) => {
    if (draft === previous) { draft.entityId = undefined; delete draft.targetLabel }
  }, { flush: 'sync' })
  watch([form, kind], ([draft, name], [previous]) => {
    if (draft !== previous) return
    savedCustomId.value = undefined
    delete draft.targetLabel
    delete draft.dictTypeId
    draft.entityName = selected.value?.value
    draft.entityId = name === 'SysErrorCode' ? '0' : undefined
    draft.fieldName = selected.value?.field || undefined
  }, { flush: 'sync' })

  watch([form, kind, () => localeState.code, group, retry], async ([draft, name, locale], [previous, last, oldLocale], invalidate) => {
    const type = selected.value
    if (draft !== previous || name !== last || locale !== oldLocale) groups.value = []
    targets.value = []
    failure.value = ''
    loading.value = false
    if (!type || !allowed.value) return
    const controller = new AbortController()
    const { signal } = controller
    invalidate(() => controller.abort())
    const list = (path: string, filters?: Row) => collectPaginatedItems<Row>((page, pageSize) =>
      request(path, { signal, query: { ...filters, page, pageSize } }), undefined, session.pagination.maxSize)
    loading.value = true
    try {
      if (name === 'SysErrorCode') {
        const items = await request<Choice[]>('/lang-texts/error-options', { signal })
        if (!signal.aborted) targets.value = dictionaryChoices(items)
        return
      }
      if (name === 'SysMenu') {
        const menus = await request<TranslationMenuOption[]>('/lang-texts/menu-options', { signal })
        menus.sort((a, b) => a.sortNo - b.sortNo)
        if (!signal.aborted) targets.value = flatten(menuHierarchy(menus)).map(row => ({
          value: row.id, label: '　'.repeat(row.depth) + (relationName(row.id, row.title) || '—'),
        }))
        return
      }
      if (!groups.value.length) {
        const rows = await list('/dict-types')
        if (signal.aborted) return
        groups.value = rows.map(row => ({ value: row.id, label: row.name?.trim() || '—' }))
      }
      if (name !== 'SysDictData') targets.value = groups.value
      else if (group.value && groups.value.some(item => item.value === group.value)) {
        const items = await list('/dict-items', { dictTypeId: group.value })
        if (!signal.aborted) targets.value = items.filter(item => item.dictTypeId === group.value)
          .map(item => ({ value: item.id, label: item.label?.trim() || '—' }))
      }
    } catch (error) {
      if (!signal.aborted) failure.value = displayError(error as Error)
    } finally {
      if (!signal.aborted) loading.value = false
    }
  })

  const notice = computed(() => {
    if (!selected.value || loading.value) return ''
    const error = kind.value === 'SysErrorCode'
    const current = error ? form.value.fieldName : form.value.entityId
    const options = targets.value
    if (!allowed.value) return t('translation.permission')
    if (current && !options.some(item => item.value === current)) return t('translation.unavailable')
    if (kind.value === 'SysDictData' && !group.value && groups.value.length) return ''
    return options.length ? '' : t('translation.empty')
  })

  function fields(base: FormField[]) {
    const result: FormField[] = [{ key: 'translationType', label: t('translation.type'), kind: 'select', required: true,
      options: translationOptions(true) }]
    const type = selected.value
    const draft = form.value
    if (kind.value === 'custom') {
      // 已关联的自定义实体没有名称查询接口，保留关系且不把内部编号填进可见输入框。
      const keys = savedCustomId.value ? ['entityName','fieldName'] : ['entityName','entityId','fieldName']
      result.push(...base.filter(field => keys.includes(field.key)))
    } else if (kind.value === 'SysErrorCode') {
      result.push({ key: 'fieldName', label: t('translation.errorCode'), kind: 'select', required: true,
        loading: loading.value, placeholder: t('translation.searchError'), options: retain(targets.value, draft.fieldName) })
    } else if (type) {
      const menu = kind.value === 'SysMenu'
      const dictionaryItem = type.value === 'SysDictData'
      if (dictionaryItem) result.push({ key: 'dictTypeId', label: t('facet.types'), kind: 'select',
        required: !draft.entityId || !!group.value, options: retain(groups.value, group.value),
        loading: loading.value && !groups.value.length, placeholder: t('translation.searchType') })
      const first = dictionaryItem && !group.value
      result.push({ key: 'entityId', kind: 'select', required: true, loading: loading.value,
        label: t(menu ? 'translation.menuTarget' : dictionaryItem ? 'translation.item' : 'facet.types'),
        placeholder: t(first ? 'translation.firstType' : menu ? 'translation.searchMenu' : dictionaryItem ? 'translation.searchItem' : 'translation.searchType'),
        disabled: !!first, options: retain(targets.value, draft.entityId, relationName(draft.entityId, draft.targetLabel)) })
    }
    const language = base.find(field => field.key === 'langCode')!
    result.push({ ...language, label: t('translation.language'), options: retain(language.options ?? [], draft.langCode) },
      { ...base.find(field => field.key === 'content')!, placeholder: t('translation.content') })
    return result
  }
  return { fields, prepare, failure, notice, reload: () => retry.value++ }
}
