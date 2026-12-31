<script setup lang="ts">
import { defineAsyncComponent } from 'vue'
import { EditIcon } from 'tdesign-icons-vue-next'
import { Textarea as TTextarea } from 'tdesign-vue-next'
import SysDict from './SysDict.vue'
import { vNativeField } from './nativeField'
import { t } from '../modules/configuration/composables/localeStore'
import { htmlToText, isRichText, textToHtml } from '../utils/sanitizeHtml'

const props = defineProps<{ disabled?: boolean; fixedFormat?: boolean; required?: boolean }>()
const content = defineModel<string>({ required: true })
const format = defineModel<string>('format', { required: true })
const TiptapEditor = defineAsyncComponent(() => import('./TiptapEditor.vue'))

function changeFormat(next: string) {
  if (props.disabled || props.fixedFormat || next === format.value) return
  content.value = isRichText(next) ? textToHtml(content.value) : htmlToText(content.value)
  format.value = next
}
</script>

<template>
  <div class="full-line notice-body-head">
    <h2 class="section-title"><EditIcon aria-hidden="true" />{{ t('notice.body') }}<span v-if="required" class="required" aria-hidden="true">*</span></h2>
    <label>{{ t('notice.format') }}
      <SysDict mode="select" code="notice_content_format" :model-value="format" :aria-label="t('notice.format')"
        :disabled="disabled || fixedFormat" @change="value => { if (typeof value === 'string') changeFormat(value) }" />
    </label>
  </div>
  <TiptapEditor v-if="isRichText(format)" v-model="content" :disabled="disabled" />
  <t-textarea v-else v-native-field v-model="content" class="full-line" :rows="12"
    :placeholder="t('notice.bodyRequired')" :aria-label="t('notice.body')" :aria-required="required" :disabled="disabled" />
</template>
