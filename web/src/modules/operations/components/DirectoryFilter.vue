<script setup lang="ts">
import { ref } from 'vue'
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import { useDirectoryChoices } from '../../organization/composables/useDirectoryChoices'
import { t } from '../../configuration/composables/messageStore'

const props = defineProps<{ kind:'tenant'|'user' }>()
const selected = defineModel<string>()
const active = ref(false)
const label = props.kind === 'tenant' ? 'space.tenant' : 'identity.login.username'
const { canRead, options, loading, problem } = useDirectoryChoices(props.kind, active)
</script>
<template>
  <AdaptiveSelect v-if="canRead" v-model="selected" filterable clearable :options="options" :loading="loading"
    :placeholder="t(label)" :aria-label="t(label)" :empty="problem ? t('common.readFailed') : t('common.noRecords')"
    @visible-change="active = $event" />
</template>
