import { computed, defineComponent, h, shallowRef, type Component } from 'vue'
import { ElSelect, type SelectInstance } from 'element-plus'
import { localeState } from '../modules/localization/locale'

/** 普通下拉和树选择共用逻辑方向、触发器宽度及视口避让规则。 */
export function useSelectGeometry() {
  const popperOptions = {
    modifiers: [
      { name: 'preventOverflow', options: { padding: 8 } },
      { name: 'flip', options: { padding: 8 } },
    ],
  }
  return computed(() => ({
    fitInputWidth: true,
    placement: localeState.direction === 'rtl' ? 'bottom-end' as const : 'bottom-start' as const,
    offset: 6,
    popperOptions,
  }))
}

/**
 * 使用 Element 的选择、联想、清空、键盘与表单校验，只规定浮层几何。
 * 选项文本超长时在面板内换行，不把弹层推出触发器所在的视口。
 */
const AdaptiveSelect = defineComponent({
  name: 'AdaptiveSelect',
  inheritAttrs: false,
  setup(_, { attrs, slots, expose }) {
    const select = shallowRef<SelectInstance>()
    expose({ focus: () => select.value?.focus(), blur: () => select.value?.blur() })
    const geometry = useSelectGeometry()
    return () => h(ElSelect as Component, {
      ref: select,
      ...geometry.value,
      ...attrs,
    }, slots)
  },
})
export default AdaptiveSelect as unknown as typeof ElSelect
