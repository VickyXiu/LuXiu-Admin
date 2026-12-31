import { defineComponent, h, onDeactivated, ref, shallowRef, withDirectives, type PropType, type Slots } from 'vue'
import { useResizeObserver } from '@vueuse/core'
import { Select, Tag, Tooltip, type SelectValue, type TdOptionProps } from 'tdesign-vue-next'
import { localeState } from '../modules/configuration/composables/localeStore'
import { vNativeField } from './nativeField'
import { slotEntries } from './slotEntries'

// 外层给 Popper 定位，内层覆盖 SelectInput 按选项内容扩宽的默认算法。
function matchTrigger(trigger: HTMLElement) {
  return { width: trigger.offsetWidth + 'px', maxWidth: 'calc(100dvw - 16px)' }
}

/** 搜索同时匹配名称和辅助编码，输入框只回显名称。 */
export function matchesNamedOption(words: string, option: { label?: string; 'data-code'?: string }) {
  return [option.label, option['data-code']].some(text => text?.toLowerCase().includes(words.trim().toLowerCase()))
}

/** 统一下拉浮层的边界、RTL 对齐和空值。选择、过滤、键盘与多选标签由 TDesign 负责。 */
export default defineComponent({
  name: 'AdaptiveSelect',
  inheritAttrs: false,
  props: {
    id: String,
    modelValue: null,
    options: Array as PropType<TdOptionProps[]>,
    disabled: Boolean,
    ariaLabel: String,
    placeholder: String,
    filterable: Boolean,
    loading: Boolean,
    clearable: Boolean,
    multiple: Boolean,
    multipleLimit: Number,
    collapseTags: Boolean,
    maxCollapseTags: Number,
    collapseTagsTooltip: Boolean,
    allowCreate: Boolean,
    valueOnClear: null,
    filterMethod: Function as PropType<(query: string) => void>,
    remote: Boolean,
    remoteMethod: Function as PropType<(query: string) => void>,
    popperClass: String,
  },
  emits: ['update:modelValue', 'change', 'visible-change'],
  setup(props, { attrs, slots, expose, emit }) {
    const select = shallowRef<InstanceType<typeof Select>>()
    const visible = ref(false)
    const popupStyle = shallowRef(matchTrigger)
    // TDesign 只在样式引用变化时重算内层宽度。仅观察当前展开的选择器，跟随筛选栏和视口变宽或收窄。
    useResizeObserver(() => visible.value ? select.value?.$el : undefined, () => {
      popupStyle.value = trigger => matchTrigger(trigger)
    })
    const input = () => select.value?.$el.querySelector('input')
    function show(open: boolean) {
      visible.value = open
      emit('visible-change', open)
    }
    onDeactivated(() => { if (visible.value) show(false) })
    expose({ focus: () => input()?.focus(), blur: () => { input()?.blur(); show(false) } })
    function update(value: SelectValue, { trigger }: { trigger: string } = { trigger: 'default' }) {
      const next = trigger === 'clear' && !props.multiple ? props.valueOnClear : value
      emit('update:modelValue', next)
      emit('change', next)
    }
    return () => {
      const entries = props.options ?? slotEntries(slots.default?.()).map(node => ({
        ...node.props, content: (node.children as Slots | null)?.default,
      } as TdOptionProps))
      const options = entries.map(item => {
        const label = String(item.label ?? '').trim()
        return !label || (label === String(item.value) && /^\d{15,}$/.test(label)) ? { ...item, label: '—' } : item
      })
      // 名称尚未加载或已失效时保留关联值，避免库将原始编码或数字编号当作标签回显。
      const selected = Array.isArray(props.modelValue) ? props.modelValue : [props.modelValue]
      for (const value of selected) {
        if (value == null || value === '' || options.some(o => o.value === value)) continue
        options.push({ value, label: props.allowCreate && !/^\d{15,}$/.test(String(value)) ? String(value) : '—' })
      }
      const collapsed = props.collapseTags ? props.maxCollapseTags ?? 1 : 0
      return withDirectives(h(Select, {
        ...attrs, ref: select, options, 'aria-label': props.ariaLabel,
        disabled: props.disabled, placeholder: props.placeholder, filterable: props.filterable,
        clearable: props.clearable, loading: props.loading,
        modelValue: props.modelValue ?? (props.multiple ? [] : undefined),
        multiple: props.multiple, max: props.multipleLimit ?? 0, creatable: props.allowCreate,
        minCollapsedNum: collapsed,
        collapsedItems: props.collapseTagsTooltip ? (_, { count }) => h(Tooltip, {
          content: selected.slice(collapsed).map(value => options.find(item => item.value === value)?.label || '—').join(' / '),
          destroyOnClose: true,
        }, { default: () => h(Tag, { class: 'cursor-help' }, () => '+' + count) }) : undefined,
        popupVisible: visible.value, onPopupVisibleChange: show,
        popupProps: {
          placement: localeState.direction === 'rtl' ? 'bottom-right' : 'bottom-left',
          overlayClassName: ['adaptive-options', props.popperClass ?? ''],
          overlayStyle: popupStyle.value,
          overlayInnerStyle: popupStyle.value,
          popperOptions: { modifiers: ['flip', 'preventOverflow'].map(name => ({ name, options: { padding: 8 } })) },
        },
        panelTopContent: slots.header ? () => slots.header!() : undefined,
        panelBottomContent: slots.footer ? () => slots.footer!() : undefined,
        onSearch: props.remoteMethod ?? props.filterMethod,
        onChange: update,
      }, { prefixIcon: slots.prefix }), [[vNativeField, props.id]])
    }
  },
})
