<script setup lang="ts">
import { computed } from 'vue'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { dictionaryChoices, t } from '../../configuration/composables/messageStore'

const props = defineProps<{ label:string; code:string; modelValue?:string|null; filter?:(value:string)=>boolean }>()
defineEmits<{ 'update:modelValue':[value:string] }>()
const session = useSessionStore()
const choices = computed(() => dictionaryChoices(session.dicts[props.code]).filter(item => !props.filter || props.filter(item.value)))
</script>
<template>
  <AdaptiveSelect :model-value="modelValue || undefined" :options="choices" clearable :aria-label="label" :placeholder="t('form.pick')"
    @update:model-value="$emit('update:modelValue',$event ?? '')" />
</template>
