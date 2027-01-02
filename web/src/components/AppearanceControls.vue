<script setup lang="ts">
/** 登录、独立流程和工作区共用外观控件。保留打开前的字段焦点，切色不改变表单。 */
import { Button as TButton } from 'tdesign-vue-next'
import { computed, nextTick, onBeforeUnmount, ref, useId } from 'vue'
import { CheckIcon as Check, CloseIcon as Close, MoonIcon as Moon, SunnyIcon as Sunny } from 'tdesign-icons-vue-next'
import { LOGIN_THEMES, type LoginTheme } from '../appearance/preferences'
import { Palette } from './icons/offlineIcons'
import { palette } from '../appearance/palette'
import { themeLabel } from '../appearance/labels'
import { useAppearance } from '../appearance/useAppearance'
import { t } from '../modules/configuration/composables/localeStore'

const props = defineProps<{ inline?: boolean }>()
const { appearance, choose, toggle, setMode } = useAppearance()
const trigger = ref<InstanceType<typeof TButton>>()
const sheet = ref<HTMLDialogElement>()
const opened = ref(false)
const dialogId = useId()
const dark = computed(() => appearance.mode === 'dark')
const quickAction = computed(() => dark.value ? t('appearance.light') : t('appearance.dark'))
let previous: HTMLElement | undefined

async function present() {
  if (opened.value) return
  const active = document.activeElement
  previous = active instanceof HTMLElement && active.matches('input,textarea') ? active : trigger.value?.$el
  opened.value = true
  await nextTick()
  const modal = sheet.value
  if (!opened.value || !modal) return
  if (typeof modal.showModal === 'function') modal.showModal()
  else modal.setAttribute('open', '')
  modal.querySelector<HTMLElement>('.theme-choice[aria-pressed="true"]')?.focus()
}

function dismiss() {
  if (!opened.value) return
  const modal = sheet.value
  opened.value = false
  // 弹层从顶层移除后再还原焦点，避免先 close() 截断离场。
  void nextTick(() => { if (!modal?.isConnected) restoreFocus() })
}

function restoreFocus() {
  if (opened.value) return
  if (previous?.isConnected) previous.focus({ preventScroll: true })
  previous = undefined
}

function pick(theme: LoginTheme) {
  if (theme !== appearance.theme) choose(theme)
  if (!props.inline) dismiss()
}

function navigate(event: KeyboardEvent) {
  if (!['ArrowDown', 'ArrowUp', 'Home', 'End'].includes(event.key)) return
  const choices = Array.from(sheet.value?.querySelectorAll<HTMLButtonElement>('.theme-choice') ?? [])
  const current = choices.indexOf(event.target as HTMLButtonElement)
  if (current < 0) return
  event.preventDefault()
  const index = event.key === 'Home' ? 0 : event.key === 'End' ? choices.length - 1 :
    (current + (event.key === 'ArrowDown' ? 1 : -1) + choices.length) % choices.length
  choices[index]?.focus()
}

onBeforeUnmount(() => {
  previous = undefined
  dismiss()
})
</script>

<template>
  <div class="appearance-controls">
    <slot v-if="!inline" name="trigger">
      <t-button variant="text" ref="trigger" class="icon-button theme-trigger" aria-haspopup="dialog"
        :aria-label="t('appearance.trigger')" :aria-description="themeLabel(appearance.theme)"
        :title="t('appearance.trigger') + ' · ' + themeLabel(appearance.theme)"
        :aria-expanded="opened" :aria-controls="opened ? dialogId : undefined"
        @mousedown.prevent @click="present"><template #icon><component :is="Palette" /></template></t-button>
    </slot>
    <t-button v-if="!inline" variant="text"
      class="icon-button mode-trigger" :title="quickAction" :aria-label="quickAction"
      :aria-pressed="dark" @mousedown.prevent @click="toggle"><template #icon><component :is="dark ? Sunny : Moon" /></template></t-button>
    <Teleport to="body" :disabled="inline">
      <Transition name="workspace-popup" :css="!inline" @after-leave="restoreFocus">
        <component :is="inline ? 'section' : 'dialog'"
          v-if="inline || opened" :id="dialogId" ref="sheet" :class="inline ? 'theme-inline' : 'theme-chooser'" :aria-label="t('appearance.title')"
          @keydown="navigate" @keydown.esc="!inline && dismiss()" @cancel.prevent="dismiss" @click.self="dismiss"
        >
          <div class="theme-inner">
            <div class="theme-line">
              <h2>{{ t('appearance.options') }}</h2>
              <t-button v-if="!inline" variant="text" class="icon-button" :aria-label="t('common.close')" @click="dismiss"><template #icon><component :is="Close" /></template></t-button>
            </div>
            <div class="theme-options">
              <button
                v-for="key in LOGIN_THEMES" :key="key" class="theme-choice" type="button" :data-theme-key="key"
                :aria-pressed="key === appearance.theme" :title="themeLabel(key)" @click="pick(key)"
              >
                <span class="theme-swatch" :style="{ background: palette[key][appearance.mode][0] }" />
                <span>{{ themeLabel(key) }}</span>
                <Check v-if="key === appearance.theme" aria-hidden="true" />
              </button>
            </div>
            <div class="theme-line theme-footer">
              <strong>{{ t('appearance.mode') }}</strong>
              <div class="mode-options" role="group" :aria-label="t('appearance.mode')">
                <t-button variant="text" :aria-pressed="!dark" @click="setMode('light', $event)"><template #icon><component :is="Sunny" /></template>{{ t('identity.login.modeLight') }}</t-button>
                <t-button variant="text" :aria-pressed="dark" @click="setMode('dark', $event)"><template #icon><component :is="Moon" /></template>{{ t('identity.login.modeDark') }}</t-button>
              </div>
            </div>
          </div>
        </component>
      </Transition>
    </Teleport>
  </div>
</template>

<style scoped>
.appearance-controls, .theme-line, .theme-choice, .mode-options { display: flex; align-items: center; }
.appearance-controls { gap: 4px; flex: none; }
.theme-chooser {
  position: fixed;
  inset: auto;
  inset-block-start: min(68px, 11dvh);
  inset-inline-end: clamp(12px, 4vw, 68px);
  width: min(324px, calc(100vw - 20px));
  max-width: none;
  max-height: calc(89dvh - 12px);
  padding: 0;
  margin: 0;
  border: 1px solid var(--border);
  background: var(--panel);
  color: var(--ink);
  border-radius: 16px;
  box-shadow: var(--float);
  overscroll-behavior: contain;
}
.theme-chooser::backdrop { background: rgb(17 21 28 / 6%); }
.theme-inner { padding: 16px 20px 20px; }
.theme-inline { width:100% }
.theme-inline .theme-inner { padding:0 }
.theme-inline .theme-options { grid-template-columns:repeat(2,minmax(0,1fr)) }
.theme-inline .theme-choice { gap:8px; padding:8px; font-size:var(--td-font-size-body-small) }
.theme-inline h2,.theme-inline strong { margin:0; font-size:var(--td-font-size-body-medium); font-weight:600 }
.theme-inline .theme-footer { flex-wrap:wrap }
.theme-line { gap: 8px; justify-content: space-between; }
.theme-options { display: grid; margin-block: 12px 16px; gap: 4px; }
.theme-choice {
  width: 100%;
  gap: 12px;
  color: var(--text);
  border-radius: 8px;
  padding: 12px 12px;
  min-height: 44px;
  text-align: start;
}
.theme-choice:hover, .mode-options button:hover { background: var(--hover); }
.theme-choice[aria-pressed=true] { background: var(--tint); color: var(--accent); font-weight:600; }
.theme-swatch { width: 20px; height: 20px; flex: none; border-radius: 50%; box-shadow: inset 0 0 0 1px var(--swatch-edge); }
.theme-choice svg { margin-inline-start: auto; width: 20px; height: 20px; }
.theme-footer { border-block-start: 1px solid var(--hair); padding-block-start: 16px; }
.mode-options { padding: 4px; border-radius: 8px; gap: 4px; background: var(--sub); border: 1px solid var(--hair); }
.mode-options .t-button { color:var(--text); border-radius: 8px; padding: 4px 12px; font-size: var(--td-font-size-body-small); }
.mode-options .t-button[aria-pressed=true] { background: var(--panel); box-shadow: var(--control-shadow); color: var(--accent); font-weight:600; }
@media (max-width: 440px) {
  .appearance-controls { gap: 0; }
  .appearance-controls .icon-button { inline-size: 32px; }
}
</style>
