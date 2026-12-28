<script setup lang="ts">
import { defineAsyncComponent } from 'vue'
import { EditPen } from '@element-plus/icons-vue'
import { ElInput, ElOption } from 'element-plus'
import ElSelect from './AdaptiveSelect'
import { t } from '../modules/localization/locale'
import { htmlToText, isRichText, textToHtml } from '../utils/sanitizeHtml'

const props = defineProps<{ disabled?: boolean; fixedFormat?: boolean }>()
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
    <h2 class="section-title"><EditPen aria-hidden="true" />{{ t('notice.body') }}</h2>
    <label>{{ t('notice.format') }}
      <el-select :model-value="format" :aria-label="t('notice.format')"
        :disabled="disabled || fixedFormat" @change="changeFormat">
        <el-option :label="t('notice.richText')" value="HTML" />
        <el-option :label="t('notice.plainText')" value="PLAIN" />
      </el-select>
    </label>
  </div>
  <TiptapEditor v-if="isRichText(format)" v-model="content" :disabled="disabled" />
  <el-input v-else v-model="content" class="full-line" type="textarea" :rows="12"
    :placeholder="t('notice.bodyRequired')" :aria-label="t('notice.body')" aria-required="true" :disabled="disabled" />
</template>
