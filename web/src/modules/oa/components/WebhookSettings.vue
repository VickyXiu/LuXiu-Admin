<script setup lang="ts">
import { Checkbox as TCheckbox, CheckboxGroup as TCheckboxGroup, FormItem as TFormItem, Input as TInput, Switch as TSwitch } from 'tdesign-vue-next'
import { fieldFeedback } from '../model/formModel'
import { vNativeField } from '../../../components/nativeField'
import { computed } from 'vue'
import type { OaWebhookInfo, OaWebhookInput } from '../../../types/v1.generated'
import { t } from '../../configuration/composables/messageStore'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import type { HookDraft } from '../model/policies'

const session = useSessionStore()
const props = defineProps<{ saved?:OaWebhookInfo; error?:string; readonly:boolean }>()
const value = defineModel<HookDraft>()
const settings = computed<OaWebhookInput|null>(()=>value.value === undefined ?
  props.saved ? {url:props.saved.url ?? '', events:props.saved.events ?? []} : null : value.value)
const keep = computed(()=>props.saved?.hasSecret && props.saved.url===settings.value?.url)
function toggle(enabled:boolean) {
  value.value = enabled ? (props.saved ? undefined : {url:'',events:[]}) : (props.saved ? null : undefined)
}
function change(fields:Partial<OaWebhookInput>) {
  if (!settings.value) return
  value.value = { ...settings.value, ...fields }
}
</script>
<template>
  <section class="hook">
    <div class="my-3 flex items-center justify-between gap-2">
      <strong>{{ t('oa.webhook') }}</strong>
      <t-switch role="switch" :aria-checked="!!settings" :model-value="!!settings" :aria-label="t('oa.webhook')" @update:model-value="toggle(!!$event)" />
    </div>
    <Transition name="form-feedback">
      <div v-if="settings">
        <t-form-item :label="t('oa.hookUrl')" required-mark>
          <t-input v-native-field :model-value="settings.url" :aria-label="t('oa.hookUrl')" :maxlength="2048" @update:model-value="change({url:$event.trim()})" />
          <small>{{ t('oa.urlHint') }}</small>
        </t-form-item>
        <t-form-item v-if="!readonly" :label="t('oa.hookSecret')" :required-mark="!keep">
          <t-input v-native-field :model-value="settings.secret ?? undefined" type="password" autocomplete="new-password" :maxlength="256"
            :aria-label="t('oa.hookSecret')" :placeholder="t(keep?'oa.keepSecret':'oa.newSecret')"
            @update:model-value="change({secret:$event || undefined})" />
        </t-form-item>
        <t-form-item :label="t('oa.hookEvents')" required-mark v-bind="fieldFeedback(error)">
          <t-checkbox-group :model-value="settings.events" :aria-label="t('oa.hookEvents')" @update:model-value="change({events:$event.map(String)})">
            <t-checkbox v-for="event in session.dicts.oa_hook_event" :key="event.value" :value="event.value" :disabled="Number(event.status) === 2">{{ event.label }}</t-checkbox>
          </t-checkbox-group>
        </t-form-item>
      </div>
    </Transition>
    <small v-if="value===null">{{ t('oa.clearHook') }}</small>
  </section>
</template>
<style scoped>
.hook { border-top:1px solid var(--td-component-stroke); font-size:var(--td-font-size-body-medium) }
small { color:var(--td-text-color-secondary); line-height:1.55; margin:4px 0 }
.t-checkbox-group { display:grid; grid-template-columns:repeat(auto-fit,minmax(min(132px,100%),1fr)); width:100%; gap:4px }
.t-checkbox { margin:0; height:auto; min-height:30px; white-space:normal }
</style>
