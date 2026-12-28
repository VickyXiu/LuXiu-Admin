<script setup lang="ts">
import { computed } from 'vue'
import { ElCollapseTransition, ElCheckbox, ElCheckboxGroup, ElFormItem, ElInput, ElSwitch } from 'element-plus'
import type { OaWebhookInfo, OaWebhookInput } from '../../types/v1.generated'
import { t } from '../localization/messages'
import { hookEvents, type HookDraft } from './policies'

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
    <div class="hook-title">
      <strong>{{ t('oa.webhook') }}</strong>
      <el-switch :model-value="!!settings" :aria-label="t('oa.webhook')" @update:model-value="toggle(!!$event)" />
    </div>
    <el-collapse-transition>
      <div v-if="settings">
        <el-form-item :label="t('oa.hookUrl')" required>
          <el-input :model-value="settings.url" :aria-label="t('oa.hookUrl')" maxlength="2048" @update:model-value="change({url:$event.trim()})" />
          <small>{{ t('oa.urlHint') }}</small>
        </el-form-item>
        <el-form-item v-if="!readonly" :label="t('oa.hookSecret')" :required="!keep">
          <el-input :model-value="settings.secret" type="password" autocomplete="new-password" maxlength="256" show-password
            :aria-label="t('oa.hookSecret')" :placeholder="t(keep?'oa.keepSecret':'oa.newSecret')"
            @update:model-value="change({secret:$event || undefined})" />
        </el-form-item>
        <el-form-item :label="t('oa.hookEvents')" required :error="error">
          <el-checkbox-group :model-value="settings.events" :aria-label="t('oa.hookEvents')" @update:model-value="change({events:$event.map(String)})">
            <el-checkbox v-for="event in hookEvents" :key="event" :value="event">{{ t('oa.event.'+event) }}</el-checkbox>
          </el-checkbox-group>
        </el-form-item>
      </div>
    </el-collapse-transition>
    <small v-if="value===null">{{ t('oa.clearHook') }}</small>
  </section>
</template>
<style scoped>
.hook { border-top:1px solid var(--el-border-color-lighter); font-size:14px }
.hook-title { display:flex; gap:8px; justify-content:space-between; align-items:center; margin-block:10px }
small { color:var(--el-text-color-secondary); line-height:1.55; margin:4px 0 }
.el-checkbox-group { display:grid; grid-template-columns:repeat(auto-fit,minmax(min(132px,100%),1fr)); width:100%; gap:4px }
.el-checkbox { margin:0; height:auto; min-height:30px; white-space:normal }
</style>
