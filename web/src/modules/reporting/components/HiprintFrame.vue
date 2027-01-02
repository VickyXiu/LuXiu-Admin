<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, shallowRef, watch, watchEffect } from 'vue'
import { useMutationObserver, useResizeObserver } from '@vueuse/core'
import OfflineIcon from '../../../components/icons/OfflineIcon.vue'
import { appearance } from '../../../appearance/useAppearance'
import { useMotionDisabled } from '../../../appearance/motion'
import { t } from '../../configuration/composables/messageStore'
import { dimensions, readLayout, saveLayout, toolsFor } from '../model/layout'
import type { createEngine, Template } from '../model/hiprint'
import type { PrintLimits, PrintSource } from '../../../types/v1.generated'

const props = defineProps<{
  layoutJson: string
  printData?: Record<string, unknown>
  source?: PrintSource
  limits?: PrintLimits
  paperSize?: string
  orientation?: string
  scale?: number
  disabled?: boolean
}>()
const emit = defineEmits<{ ready: []; changed: []; escape: []; error: [message:string] }>()
const frame = ref<HTMLIFrameElement>()
const motionDisabled = useMotionDisabled()
const toolbox = shallowRef<HTMLElement>()
const preview = props.printData !== undefined
const nonce = Array.from(crypto.getRandomValues(new Uint8Array(16)), n => n.toString(16).padStart(2, '0')).join('')
const contents = `<!doctype html><meta charset="utf-8"><meta http-equiv="Content-Security-Policy"
  content="default-src 'none'; script-src 'nonce-${nonce}'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; connect-src 'none'; base-uri 'none'; form-action 'none'">
  ${preview ? '<div id="paper"></div>' : '<main id="studio"><aside id="tools"></aside><section id="viewport"><div id="panels"></div><div id="paper"></div></section><aside id="settings"></aside></main>'}`
let engine: Awaited<ReturnType<typeof createEngine>> | undefined
let template: Template | undefined
const box = computed(() => toolsFor(props.source, props.limits))
const icons = ['text','text-block','braces-line','table-line','subtract-line','subtract-line','rectangle-line','barcode-line','qr-code-line']

// 仅计算屏幕预览比例，纸张尺寸和打印比例仍由原始模板决定。
function fitPreview() {
  const doc = frame.value?.contentDocument
  const paper = doc?.getElementById('paper')
  const sheet = paper?.querySelector<HTMLElement>('.hiprint-printPaper')
  if (!doc || !paper || !sheet?.offsetWidth || !sheet.offsetHeight) return
  const { clientWidth, clientHeight } = doc.documentElement
  const scale = Math.min(1, (clientWidth - 8) / sheet.offsetWidth, (clientHeight - 8) / sheet.offsetHeight)
  if (scale > 0) paper.style.setProperty('--preview-scale', String(scale))
}
if (preview) useResizeObserver(frame, fitPreview)

function applyTheme() {
  const body = frame.value?.contentDocument?.body
  if (!body || !frame.value) return
  body.classList.toggle('dark', appearance.mode === 'dark')
  body.classList.toggle('motion-off', motionDisabled.value)
  const style = getComputedStyle(frame.value)
  for (const key of ['accent','panel','border','ink','sub','muted','bad','td-font-size-body-medium','td-font-size-body-small','td-comp-size-m','td-comp-paddingLR-s','motion-fast','motion-base','ease-standard']) {
    body.style.setProperty(key === 'border' ? '--line' : '--' + key, style.getPropertyValue('--' + key))
  }
}
watch([appearance, motionDisabled], applyTheme, { flush:'post' })
useMutationObserver(document.documentElement, applyTheme, { attributes:true, attributeFilter:['data-density'] })
watch([() => props.paperSize, () => props.orientation], ([paper, direction]) => {
  if (!template || !paper || !direction) return
  try {
    const size = dimensions(paper, direction)
    template.setPaper(size.width, size.height)
  } catch { emit('error', t('printing.unsupported')) }
})
watch(() => props.scale, scale => { if (scale) template?.zoom(scale) })
watch([box, toolbox], ([group, target]) => {
  if (target && template) engine?.bindTools(group, template)
}, { flush:'post' })
watchEffect(() => { if (toolbox.value) toolbox.value.parentElement!.inert = !!props.disabled })

async function load() {
  const el = frame.value
  if (!el || engine) return
  let layout: ReturnType<typeof readLayout>
  try {
    layout = readLayout(props.layoutJson, props.limits)
  } catch {
    emit('error', t('printing.unsupported'))
    return
  }
  const { paperSize, orientation } = props
  try {
    const { createEngine } = await import('../model/hiprint')
    if (frame.value !== el) return
    const loaded = await createEngine(el, nonce)
    if (frame.value !== el) return
    engine = loaded
  } catch {
    if (frame.value === el) emit('error', t('printing.loadFailed'))
    return
  }
  try {
    applyTheme()
    if (preview) {
      engine.preview(layout, props.printData!)
      fitPreview()
    } else {
      template = engine.design(layout, box.value, () => emit('changed'))
      // 只同步引擎加载期间发生的纸张切换，保留已存布局的自定义尺寸。
      if (props.paperSize && props.orientation && (paperSize !== props.paperSize || orientation !== props.orientation)) {
        const size = dimensions(props.paperSize, props.orientation)
        template.setPaper(size.width, size.height)
      }
      // iframe 内的按键不会冒泡到外层 PageDialog，转交未被编辑器消费的 Esc。
      el.contentDocument!.addEventListener('keydown', onFrameKey)
      const settings = el.contentDocument!.getElementById('settings')
      if (settings) settings.dataset.placeholder = t('printing.properties')
      toolbox.value = el.contentDocument!.getElementById('tools')!
      await nextTick()
    }
    emit('ready')
  } catch {
    if (frame.value) emit('error', t('printing.unsupported'))
  }
}

function insert(index: number) {
  if (!engine || !template || props.disabled) return
  const layout = template.getJson()
  const active = template.editingPanel.index
  const panel = layout.panels[active]
  const { tid, ...tool } = box.value.tools[index]
  const position = 16 + (panel.printElements.length % 12) * 18
  const options = { left:16, top:position, ...('options' in tool && tool.options), title:tool.title, ...('field' in tool && {field:tool.field}) }
  panel.printElements.push({ printElementType:tool, options })
  template.update(engine.local(layout), active)
  emit('changed')
}
function serialize() {
  if (!template) throw new Error(t('common.loading'))
  return saveLayout(template.getJson(), props.limits)
}
function onFrameKey(event: KeyboardEvent) {
  if (event.key === 'Escape' && !event.defaultPrevented && !event.isComposing && !event.repeat) emit('escape')
}
onBeforeUnmount(() => {
  frame.value?.contentDocument?.removeEventListener('keydown', onFrameKey)
  engine = undefined
  template = undefined
})
defineExpose({ serialize, clear: () => template?.clear(), print: () => frame.value?.contentWindow?.print() })
</script>

<template>
  <iframe ref="frame" class="print-frame" :title="t(preview ? 'common.preview' : 'printing.designer')"
    :srcdoc="contents" referrerpolicy="no-referrer" @load="load" />
  <Teleport v-if="toolbox" :to="toolbox">
    <template v-for="(item, index) in box.tools" :key="item.tid + item.title">
      <h4 v-if="index === 0">{{ t('printing.elements') }}</h4>
      <h4 v-else-if="index === icons.length && source?.fields?.length">{{ t('printing.bindField') }}</h4>
      <h4 v-if="index === box.tools.length - (limits?.systemVariables?.length ?? 0)">{{ t('wave.system') }}</h4>
      <div class="ep-draggable-item" :tid="item.tid" tabindex="0" role="button" :title="item.title" @keydown.enter.prevent="insert(index)"
        @keydown.space.prevent="insert(index)" @click="insert(index)">
        <OfflineIcon :name="'ri:' + (icons[index] ?? 'link')" :style="{ transform:item.type === 'vline' ? 'rotate(90deg)' : undefined }" aria-hidden="true" />{{ item.title }}
      </div>
    </template>
  </Teleport>
</template>

<style scoped>
.print-frame { display:block; width:100%; min-width:0; height:clamp(420px,58dvh,840px); border:1px solid var(--border); border-radius:8px; }
</style>
