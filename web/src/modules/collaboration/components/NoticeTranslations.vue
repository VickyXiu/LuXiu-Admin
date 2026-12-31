<script setup lang="ts">
import { Button as TButton } from 'tdesign-vue-next'
import { BookIcon as Collection } from 'tdesign-icons-vue-next'
import { computed, ref } from 'vue'
import { request } from '../../../utils/apiClient'
import { useRequestError } from '../../../hooks/useRequestError'
import DynamicFormDialog from '../../../components/DynamicFormDialog.vue'
import { activeLanguages } from '../../configuration/composables/activeLanguagesStore'
import { t } from '../../configuration/composables/messageStore'
import type { NoticeLanguages, NoticeTranslationBatch } from '../../../types/v1.generated'

const props = defineProps<{id:string; disabled?:boolean}>()
const emit = defineEmits<{saved:[]}>()
const path = '/notices/' + props.id + '/translations'
const showError = useRequestError()
const source = ref<NoticeLanguages>()
const busy = ref(false)
defineExpose({ active: computed(() => busy.value || !!source.value) })
const error = ref<Error>()
const form = ref<Record<string,string>>({})
const fields = computed(() => activeLanguages.value.flatMap(({name,code}) => [
  {key:'title_'+code,label:name+' · '+t('notice.titleLabel'),max:200},
  {key:'content_'+code,label:name+' · '+t('notice.body'),kind:'textarea' as const,validate:(v:unknown) => [...String(v)].length > 1_000_000 ? t('wave.noticeLimit') : ''},
]))
async function open() {
  if (busy.value) return
  busy.value = true
  try {
    const data = await request<NoticeLanguages>(path)
    form.value = {}
    for (const item of data.translations ?? []) {
      form.value['title_'+item.langCode] = item.title ?? ''
      form.value['content_'+item.langCode] = item.content ?? ''
    }
    error.value = undefined
    source.value = data
  } catch (e) { showError(e) }
  finally { busy.value = false }
}
async function save() {
  if (busy.value || !source.value) return
  const {version,contentVersion,translations:original} = source.value
  const translations = activeLanguages.value.map(({code}) => ({
    langCode:code,title:form.value['title_'+code]?.trim() ?? '',content:form.value['content_'+code]?.trim() ?? '',
  })).filter(item => {
    const old = original?.find(row => row.langCode === item.langCode)
    return item.title !== (old?.title ?? '') || item.content !== (old?.content ?? '')
  })
  if (!translations.length) { source.value = undefined; return }
  busy.value = true
  try {
    const body:NoticeTranslationBatch = {version,contentVersion,translations}
    await request(path,{method:'PUT',body})
    source.value = undefined
  } catch (e) { error.value = e as Error; return }
  finally { busy.value = false }
  emit('saved')
}
</script>
<template>
  <t-button theme="default" variant="outline" :disabled="disabled" :loading="busy" @click="open"><template #icon><Collection /></template>{{ t('localization.content') }}</t-button>
  <DynamicFormDialog v-if="source" v-model="form" open :fields="fields" :pending="busy" :error="error"
    :title="t('localization.content') + ' · ' + source.title" @close="source=undefined" @submit="save">
    <template #before-fields><small>{{ t('settings.clearTranslation') }} {{ t('wave.noticeRevise') }}</small></template>
  </DynamicFormDialog>
</template>
