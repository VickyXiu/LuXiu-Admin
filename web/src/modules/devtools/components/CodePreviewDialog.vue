<script setup lang="ts">
import { computed, ref, shallowRef } from 'vue'
import { ElButton, ElMessage, ElTabPane, ElTabs, ElTag } from 'element-plus'
import { Close, CopyDocument } from '@element-plus/icons-vue'
import { PageDialog } from '../../../components/PageOverlays'
import { t } from '../../localization/locale'
import type { PreviewFile as CodeFile } from '../preview'

const props = defineProps<{ title: string; files: CodeFile[] }>()
defineEmits<{ close: [] }>()
const selected = ref(0)
const file = computed(() => props.files[selected.value])
const highlight = shallowRef<typeof import('../highlightCode').highlightCode>()
const highlighted = computed(() => file.value && highlight.value?.(file.value))
void import('../highlightCode').then(module => { highlight.value = module.highlightCode })
async function copy() {
  if (!file.value) return
  try {
    await navigator.clipboard.writeText(file.value.content)
    ElMessage.success(t('common.copied'))
  } catch { ElMessage.warning(t('openapi.copyManually')) }
}
</script>

<template>
  <PageDialog :model-value="true" width="min(1000px, 96vw)" :title="title" @close="$emit('close')">
    <el-tabs v-if="files.length > 1" v-model="selected" :aria-label="title">
      <el-tab-pane v-for="(item, i) in files" :key="item.path" :name="i">
        <template #label><span class="file-tab" :title="item.path">{{ item.path.split('/').at(-1) }}</span></template>
      </el-tab-pane>
    </el-tabs>
    <section v-if="file" class="code-preview">
      <header class="code-header">
        <span class="file-path" dir="ltr" :title="file.path">{{ file.path }}</span>
        <el-tag v-if="highlighted" size="small" effect="light">{{ highlighted.label }}</el-tag>
        <el-button type="primary" text :icon="CopyDocument" @click="copy">{{ t('common.copy') }}</el-button>
      </header>
      <pre :key="file.path" dir="ltr" tabindex="0" :aria-label="file.path"><code v-if="highlighted" class="hljs" v-html="highlighted.html"></code><code v-else>{{ file.content }}</code></pre>
    </section>
    <p v-else>{{ t('common.noRecords') }}</p>
    <template #footer>
      <el-button :icon="Close" @click="$emit('close')">{{ t('common.close') }}</el-button>
      <slot name="actions" />
    </template>
  </PageDialog>
</template>

<style scoped>
.file-tab { max-width: min(27ch, 55vw); overflow: hidden; text-overflow: ellipsis; }
.code-preview { min-width: 0; border: 1px solid var(--border); border-radius: 10px; overflow: hidden; background: var(--panel); }
.code-header { display: flex; flex-wrap: wrap; align-items: center; gap: 4px 12px; padding: 6px 10px 6px 16px; border-bottom: 1px solid var(--border); background: var(--hover); }
.file-path { flex: 1 1 12rem; min-width: 0; overflow-wrap: anywhere; color: var(--text); font: 13px/1.5 Consolas, monospace; }
pre { margin: 0; padding: 16px; max-height: 52dvh; overflow: auto; color: var(--ink); font: 13px/1.65 Consolas, monospace; tab-size: 2; }
code { font: inherit; }
@media (max-width: 540px) {
  .code-header { padding: 10px 12px 6px; justify-content: space-between; }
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
