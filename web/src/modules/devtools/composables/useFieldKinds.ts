import { computed } from 'vue'
import { dictionaryChoices } from '../../configuration/composables/messageStore'
import { useSessionStore } from '../../tenancy/composables/sessionStore'

export const fieldKinds = {
  text: 'devtools.formBuilder.text',
  textarea: 'devtools.formBuilder.textarea',
  integer: 'devtools.formBuilder.integer',
  select: 'devtools.formBuilder.select',
  user: 'devtools.formBuilder.user',
  switch: 'devtools.formBuilder.switch',
  date: 'devtools.formBuilder.date',
} as const

export type FieldKind = keyof typeof fieldKinds

// 字典决定工具栏与属性面板的顺序和名称。渲染器只接收已支持的控件类型。
export function useFieldKinds() {
  const session = useSessionStore()
  return computed(() => dictionaryChoices(session.dicts.form_field_kind)
    .filter((item): item is { value: FieldKind; label: string } => Object.hasOwn(fieldKinds, item.value)))
}
