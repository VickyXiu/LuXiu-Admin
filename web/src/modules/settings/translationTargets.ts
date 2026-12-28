import { computed, ref, shallowRef, watch, type Ref } from 'vue'
import type { FormField } from '../../components/DynamicFormDialog.vue'
import { collectPaginatedItems, displayError, request, type Row } from '../../utils/apiClient'
import { flatten, menuHierarchy } from '../directory/resources'
import { useSessionStore } from '../identity/stores/sessionStore'
import { translatableErrors } from '../localization/localeTexts'
import { t } from '../localization/messages'

const presets = [
  { value: 'SysMenu', label: 'translation.menu', field: 'title' },
  { value: 'SysDictType', label: 'translation.dictType', field: 'name' },
  { value: 'SysDictData', label: 'translation.itemLabel', field: 'label' },
  { value: 'SysErrorCode', label: 'translation.error', field: '' },
]
const preset = (name: string) => presets.find(item => item.value === name)
export const translationOptions = () => presets.map(({ value, label }) => ({ value, label: t(label) }))
export const translationLabel = (name: string) => t(preset(name)?.label ?? 'translation.custom')

type Choice = { value: string; label: string }
function retain(options: Choice[], value?: string) {
  return !value || options.some(item => item.value === value) ? options : [{ value, label: value }, ...options]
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
  const allowed = computed(() => kind.value === 'SysMenu' ? session.allowed('menus.manage') : canReadDicts.value)
  const errors = computed(() => Object.keys(translatableErrors).map(key => {
    const value = key.slice('error.'.length)
    return { value, label: value + ' · ' + t(key) }
  }))

  // 下拉联动只影响当前草稿。已有记录的类型和目标在打开前恢复，避免误报未保存。
  async function prepare(draft: Row) {
    const type = preset(draft.entityName)
    draft.translationType = type?.value ?? 'custom'
    draft.entityId = String(draft.entityId)
    if (type?.value !== 'SysDictData' || !canReadDicts.value) return
    try {
      const item = await request('/dict-items/' + encodeURIComponent(draft.entityId))
      if (item.dictTypeId) draft.dictTypeId = item.dictTypeId
    } catch {
      // 旧记录可能已经失去对应项。保持原 ID 直到用户明确重新指定。
    }
  }

  watch([form, group], ([draft], [previous]) => {
    if (draft === previous) draft.entityId = undefined
  }, { flush: 'sync' })
  watch([form, kind], ([draft, name], [previous]) => {
    if (draft !== previous) return
    delete draft.dictTypeId
    draft.entityName = selected.value?.value
    draft.entityId = name === 'SysErrorCode' ? '0' : undefined
    draft.fieldName = selected.value?.field || undefined
  }, { flush: 'sync' })

  watch([form, kind, group, retry], async ([draft, name], [previous, last], invalidate) => {
    const type = selected.value
    if (draft !== previous || name !== last) groups.value = []
    targets.value = []
    failure.value = ''
    loading.value = false
    if (!type || name === 'SysErrorCode' || !allowed.value) return
    const controller = new AbortController()
    const { signal } = controller
    invalidate(() => controller.abort())
    const list = (path: string, filters?: Row) => collectPaginatedItems<Row>((page, pageSize) =>
      request(path, { signal, query: { ...filters, page, pageSize } }), undefined, session.pagination.maxSize)
    loading.value = true
    try {
      if (name === 'SysMenu') {
        const menus = await list('/menus')
        if (!signal.aborted) targets.value = flatten(menuHierarchy(menus)).map(row => ({
          value: row.id, label: '　'.repeat(row.depth) + row.title + ' · ' + row.code,
        }))
        return
      }
      if (!groups.value.length) {
        const rows = await list('/dict-types')
        if (signal.aborted) return
        groups.value = rows.map(row => ({ value: row.id, label: row.name + ' · ' + row.code }))
      }
      if (name !== 'SysDictData') targets.value = groups.value
      else if (group.value && groups.value.some(item => item.value === group.value)) {
        const items = await list('/dict-items', { dictTypeId: group.value })
        if (!signal.aborted) targets.value = items.filter(item => item.dictTypeId === group.value)
          .map(item => ({ value: item.id, label: item.label + ' · ' + item.value }))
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
    const options = error ? errors.value : targets.value
    if (!error && !allowed.value) return t('translation.permission')
    if (current && !options.some(item => item.value === current)) return t('translation.unavailable')
    if (kind.value === 'SysDictData' && !group.value && groups.value.length) return ''
    return options.length ? '' : t('translation.empty')
  })

  function fields(base: FormField[]) {
    const result: FormField[] = [{ key: 'translationType', label: t('translation.type'), kind: 'select', required: true,
      options: [...translationOptions(), { value: 'custom', label: t('translation.custom') }] }]
    const type = selected.value
    const draft = form.value
    if (kind.value === 'custom') {
      result.push(...base.filter(field => ['entityName','entityId','fieldName'].includes(field.key)))
    } else if (kind.value === 'SysErrorCode') {
      result.push({ key: 'fieldName', label: t('translation.errorCode'), kind: 'select', required: true,
        placeholder: t('translation.searchError'), options: retain(errors.value, draft.fieldName) })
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
        disabled: !!first, options: retain(targets.value, draft.entityId) })
    }
    const language = base.find(field => field.key === 'langCode')!
    result.push({ ...language, label: t('translation.language'), options: retain(language.options ?? [], draft.langCode) },
      { ...base.find(field => field.key === 'content')!, placeholder: t('translation.content') })
    return result
  }
  return { fields, prepare, failure, notice, reload: () => retry.value++ }
}
