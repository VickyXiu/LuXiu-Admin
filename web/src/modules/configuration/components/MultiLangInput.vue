<script setup lang="ts">
import { Button as TButton, Input as TInput } from 'tdesign-vue-next'
import { vNativeField } from '../../../components/nativeField'
import { CheckIcon as Check, CloseIcon as Close } from 'tdesign-icons-vue-next'
import { computed, ref } from 'vue'
import { Globe } from '../../../components/icons/offlineIcons'
import ListQueryError from '../../../components/ListQueryError.vue'
import { PageDialog } from '../../../components/PageOverlays'
import { usePageGuard } from '../../../hooks/workspaceState'
import { localeState, t } from '../composables/messageStore'
import type { useContentTranslations } from '../composables/useContentTranslations'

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
  <div class="multi-lang-input flex min-w-0 flex-wrap items-center gap-1">
    <t-input v-native-field class="flex-[1_1_160px] min-w-[140px]" v-bind="$attrs" :model-value="model ?? undefined" :disabled="disabled || !!editor.saved"
      clearable @update:model-value="input" />
    <t-button v-if="editor.allowed" theme="default" variant="outline" class="language-trigger" :class="{ filled }"
      :disabled="disabled || editor.loading" :aria-label="t('translation.settings')" aria-haspopup="dialog" :aria-expanded="open && !editor.loading" @click="show">
      <template #icon><Globe /></template>{{ t('translation.settings') }}
    </t-button>
  </div>
  <PageDialog v-if="editor.allowed && open" :preparing="editor.loading" :model-value="true" width="min(560px,94vw)"
    :title="t('translation.settings')" :close-on-click-modal="false" :before-close="() => open=false">
    <ListQueryError v-if="editor.failure" :error="editor.failure" retryable @retry="show" />
    <p v-else-if="!editor.languages.length">{{ t('bundle.empty') }}</p>
    <div v-else class="translation-fields grid min-w-0 gap-3" @keydown.enter.stop="confirmOnEnter">
      <label v-for="lang in editor.languages" :key="lang.code">
        <span>{{ lang.name }} <small>{{ lang.code }}</small></span>
        <t-input v-native-field v-model="draft[lang.code]" :aria-label="lang.name + ' · ' + lang.code" :maxlength="$attrs.maxlength as number | undefined"
          :dir="lang.direction === 'RTL' ? 'rtl' : 'ltr'" :placeholder="t('translation.content')" clearable />
      </label>
      <small>{{ t('settings.clearTranslation') }}</small>
    </div>
    <template #footer>
      <t-button theme="default" variant="outline" @click="open=false"><template #icon><Close /></template>{{ t('common.cancel') }}</t-button>
      <t-button theme="primary" :disabled="editor.loading || !editor.languages.length || !!editor.failure" @click="confirm"><template #icon><Check /></template>{{ t('form.confirm') }}</t-button>
    </template>
  </PageDialog>
</template>

<style scoped>
.language-trigger.filled { color: var(--accent); background: var(--tint); }
.translation-fields label { display: grid; grid-template-columns: minmax(0, 130px) minmax(0, 1fr); gap: 12px; align-items: center; font-size: var(--td-font-size-body-small); color: var(--ink); overflow-wrap: anywhere; }
.translation-fields small { color: var(--muted); font-size: var(--td-font-size-body-small); }
.translation-fields span small { display: block; }
@media (max-width: 540px) {
  .translation-fields label { grid-template-columns: minmax(0, 1fr); gap: 8px; }
  .translation-fields span small { display: inline; margin-inline-start: 8px; }
}
</style>
