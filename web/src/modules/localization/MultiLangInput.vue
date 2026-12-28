<script setup lang="ts">
import { Check, Close } from '@element-plus/icons-vue'
import { computed, ref } from 'vue'
import { ElButton, ElInput } from 'element-plus'
import { Globe } from '../menu/offlineIcons'
import ListQueryError from '../../components/ListQueryError.vue'
import { PageDialog } from '../../components/PageOverlays'
import { usePageGuard } from '../../hooks/workspaceState'
import { localeState, t } from './messages'
import type { useContentTranslations } from './contentTranslations'

defineOptions({ inheritAttrs: false })
const props = defineProps<{ editor:ReturnType<typeof useContentTranslations>; disabled?:boolean }>()
const model = defineModel<string | null>()
const open = ref(false)
const draft = ref<Record<string,string>>({})
const initial = ref<Record<string,string>>({})
const source = ref(model.value)
// 只有明确确认了当前语言的覆写，主输入框才继续联动该译文。
const linked = ref(false)
const filled = computed(() => props.editor.languages.some(lang => props.editor.values[lang.code]?.trim()))
const changed = (code:string) => (draft.value[code] ?? '').trim() !== (initial.value[code] ?? '').trim()
usePageGuard(() => open.value && props.editor.languages.some(lang => changed(lang.code)), () => false)

async function show() {
  const editor = props.editor
  if (props.disabled || !editor.allowed || editor.loading) return
  open.value = true
  if (!editor.languages.length) await editor.load()
  if (!open.value || editor.loading || editor.failure) return
  const code = localeState.code
  // 主字段只作为缺少当前语种译文时的参考，不把未修改的回填值写成覆写。
  initial.value = { ...editor.values, [code]: editor.values[code] ?? model.value ?? '' }
  draft.value = { ...initial.value }
}

function confirm() {
  const editor = props.editor
  if (props.disabled || !editor.allowed || editor.loading || editor.failure) return
  for (const { code } of editor.languages) {
    if (!changed(code)) continue
    const text = draft.value[code].trim()
    editor.values[code] = text
    if (code === localeState.code && !editor.saved) {
      linked.value = !!text
      model.value = text || source.value
    }
  }
  open.value = false
}

function confirmOnEnter(event:KeyboardEvent) {
  if (event.isComposing) return
  event.preventDefault()
  confirm()
}

function input(value:string) {
  model.value = value
  const code = localeState.code
  if (linked.value) props.editor.values[code] = value
  else source.value = value
}
</script>

<template>
  <el-input class="multi-lang-input" v-bind="$attrs" :model-value="model" :disabled="disabled || !!editor.saved"
    clearable @update:model-value="input">
    <template v-if="editor.allowed" #append>
      <el-button text :icon="Globe" class="language-trigger" :class="{ filled }" :disabled="disabled || editor.loading"
        :title="t('translation.settings')" :aria-label="t('translation.settings')" aria-haspopup="dialog"
        :aria-expanded="open" @click="show" />
    </template>
  </el-input>
  <PageDialog v-if="editor.allowed && open" :model-value="true" append-to-body width="min(560px,94vw)"
    :title="t('translation.settings')" :close-on-click-modal="false" :before-close="() => open=false">
    <p v-if="editor.loading">{{ t('common.loading') }}</p>
    <ListQueryError v-else-if="editor.failure" :error="editor.failure" retryable @retry="show" />
    <p v-else-if="!editor.languages.length">{{ t('bundle.empty') }}</p>
    <div v-else class="translation-fields" @keydown.enter.stop="confirmOnEnter">
      <label v-for="lang in editor.languages" :key="lang.code">
        <span>{{ lang.name }} <small>{{ lang.code }}</small></span>
        <el-input v-model="draft[lang.code]" :aria-label="lang.name + ' · ' + lang.code" :maxlength="$attrs.maxlength as number | undefined"
          :dir="lang.direction === 'RTL' ? 'rtl' : 'ltr'" :placeholder="t('translation.content')" clearable />
      </label>
      <small>{{ t('settings.clearTranslation') }}</small>
    </div>
    <template #footer>
      <el-button :icon="Close" @click="open=false">{{ t('common.cancel') }}</el-button>
      <el-button :icon="Check" type="primary" :disabled="editor.loading || !editor.languages.length || !!editor.failure" @click="confirm">{{ t('form.confirm') }}</el-button>
    </template>
  </PageDialog>
</template>

<style scoped>
.multi-lang-input :deep(.el-input-group__append) { padding: 0; background: var(--sub); }
.language-trigger.el-button { position: relative; margin: 0; min-block-size: 0; align-self: stretch; width: 40px; padding: 0; color: var(--muted); background: transparent; border-radius: inherit; }
.language-trigger :deep(.el-icon) { font-size: 18px; }
.language-trigger:hover, .language-trigger.filled { color: var(--accent); background: var(--tint); }
.language-trigger.filled::after { content: ''; position: absolute; inset-block-start: 5px; inset-inline-end: 5px; width: 6px; height: 6px; border-radius: 50%; background: var(--accent); }
.language-trigger:focus-visible { outline: 2px solid var(--accent); outline-offset: -2px; }
.language-trigger:disabled { opacity: .6; cursor: default; }
.translation-fields { display: grid; gap: 14px; min-width: 0; }
.translation-fields label { display: grid; grid-template-columns: minmax(0, 130px) minmax(0, 1fr); gap: 12px; align-items: center; font-size: 13px; color: var(--ink); overflow-wrap: anywhere; }
.translation-fields small { color: var(--muted); font-size: 12px; }
.translation-fields span small { display: block; }
@media (max-width: 540px) {
  .translation-fields label { grid-template-columns: minmax(0, 1fr); gap: 6px; }
  .translation-fields span small { display: inline; margin-inline-start: 6px; }
}
</style>
