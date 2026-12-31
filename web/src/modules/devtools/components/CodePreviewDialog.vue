<script setup lang="ts">
import { Button as TButton, TabPanel as TTabPanel, Tabs as TTabs, Tag as TTag, MessagePlugin } from 'tdesign-vue-next'
import { computed, ref, shallowRef } from 'vue'
import { useClipboard, useResizeObserver } from '@vueuse/core'
import { CloseIcon as Close, FileCopyIcon as CopyDocument } from 'tdesign-icons-vue-next'
import { PageDialog } from '../../../components/PageOverlays'
import { t } from '../../configuration/composables/localeStore'
import type { PreviewFile as CodeFile } from '../composables/useCodePreview'

const props = defineProps<{ title: string; files: CodeFile[] }>()
defineEmits<{ close: [] }>()
const selected = ref(0)
const tabs = shallowRef<InstanceType<typeof TTabs>>()
// TDesign 切换文件时会平移导航栏，但仅缩窄容器时不会重新定位已选文件。
const navVersion = ref(0)
let measuredWidth = 0
const nav = () => tabs.value?.$el.querySelector('.t-tabs__nav-scroll') as HTMLElement | undefined
useResizeObserver(nav, () => {
  const bar = nav()
  const current = bar?.querySelector<HTMLElement>('.t-tabs__nav-item.t-is-active')
  if (!bar || !current) return
  const bounds = bar.getBoundingClientRect()
  if (!bounds.width || bounds.width === measuredWidth) return
  measuredWidth = bounds.width
  const active = current.getBoundingClientRect()
  const padding = parseFloat(getComputedStyle(bar).scrollPaddingInline) || 0
  if (active.left >= bounds.left + padding && active.right <= bounds.right - padding) return
  current.scrollIntoView({ inline:'nearest', block:'nearest' })
  // 库用 transform 控制箭头。发生原生滚动后仅重建页签，按新宽度同步偏移和箭头，保留代码区滚动位置。
  if (bar.scrollLeft) navVersion.value++
})
const file = computed(() => props.files[selected.value])
const highlight = shallowRef<typeof import('../model/highlightCode').highlightCode>()
const highlighted = computed(() => file.value && highlight.value?.(file.value))
void import('../model/highlightCode').then(module => { highlight.value = module.highlightCode })
const { copy:copyText } = useClipboard({ legacy:true })
async function copy() {
  if (!file.value) return
  try {
    await copyText(file.value.content)
    MessagePlugin.success(t('common.copied'))
  } catch { MessagePlugin.warning(t('openapi.copyManually')) }
}
</script>

<template>
  <PageDialog class="code-preview-dialog" :model-value="true" width="min(1000px, 96vw)" :title="title" @close="$emit('close')">
    <t-tabs v-if="files.length > 1" :key="navVersion" ref="tabs" class="file-tabs tabs-nav-only" v-model="selected" scroll-position="center" :aria-label="title">
      <t-tab-panel v-for="(item, i) in files" :key="item.path" :value="i">
        <template #label><span class="file-tab" :title="item.path">{{ item.path.split('/').at(-1) }}</span></template>
      </t-tab-panel>
    </t-tabs>
    <section v-if="file" class="code-preview">
      <header class="code-header">
        <span class="file-path" dir="ltr" :title="file.path">{{ file.path }}</span>
        <t-tag v-if="highlighted" size="small" variant="light">{{ highlighted.label }}</t-tag>
        <t-button theme="primary" variant="text" @click="copy"><template #icon><CopyDocument /></template>{{ t('common.copy') }}</t-button>
      </header>
      <pre :key="file.path" dir="ltr" tabindex="0" :aria-label="file.path"><code v-if="highlighted" class="hljs" v-html="highlighted.html"></code><code v-else>{{ file.content }}</code></pre>
    </section>
    <p v-else>{{ t('common.noRecords') }}</p>
    <template #footer>
      <t-button theme="default" variant="outline" @click="$emit('close')"><template #icon><Close /></template>{{ t('common.close') }}</t-button>
      <slot name="actions" />
    </template>
  </PageDialog>
</template>

<style scoped>
.file-tabs { container-type:inline-size }
.file-tabs :deep(.t-tabs__nav-scroll) { scroll-padding-inline:40px }
.file-tab { display:block; max-width: min(27ch, 55vw, max(8ch, 100cqi - 112px)); overflow: hidden; text-overflow: ellipsis; }
.code-preview { display: flex; flex-direction: column; min-width: 0; min-height: 0; border: 1px solid var(--border); border-radius: 8px; overflow: hidden; background: var(--panel); }
.code-header { display: flex; flex: none; flex-wrap: wrap; align-items: center; gap: 4px 12px; padding: 8px 12px 8px 16px; border-bottom: 1px solid var(--border); background: var(--hover); }
.file-path { flex: 1 1 12rem; min-width: 0; overflow-wrap: anywhere; color: var(--text); font: 13px/1.5 Consolas, monospace; }
pre { margin: 0; min-height: 0; padding: 16px; overflow: auto; color: var(--ink); font: 13px/1.65 Consolas, monospace; tab-size: 2; }
code { font: inherit; }
@media (max-width: 540px) {
  .code-header { padding: 12px 12px 8px; justify-content: space-between; }
  .file-path { flex-basis: 100%; }
  pre { padding: 12px; }
}
.hljs { --keyword: #9a316a; --string: #106645; --name: #2558b0; --number: #9c4c13; }
:root[data-mode='dark'] .hljs { --keyword: #ff9dc5; --string: #8cdfbb; --name: #95c4ff; --number: #ffc28c; }
.hljs :deep(:is(.hljs-keyword,.hljs-literal,.hljs-meta,.hljs-name)) { color: var(--keyword); }
.hljs :deep(:is(.hljs-title,.hljs-attr,.hljs-attribute,.hljs-type,.hljs-built_in)) { color: var(--name); }
.hljs :deep(:is(.hljs-string,.hljs-regexp)) { color: var(--string); }
.hljs :deep(:is(.hljs-number,.hljs-symbol)) { color: var(--number); }
.hljs :deep(.hljs-comment) { color: var(--muted); font-style: italic; }
</style>
