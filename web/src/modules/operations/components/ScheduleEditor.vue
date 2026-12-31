<script setup lang="ts">
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { computed, ref } from 'vue'
import DynamicFormDialog, { type FormField } from '../../../components/DynamicFormDialog.vue'
import { request } from '../../../utils/apiClient'
import { dictionaryChoices, t } from '../../configuration/composables/messageStore'
import { useRecordAction } from '../../../hooks/useRecordAction'
import type { ScheduledTask } from '../../../types/v1.generated'
import { describeCron, validCron, scheduleInput } from '../model/taskSchedule'

const props = defineProps<{ task:ScheduledTask }>()
const emit = defineEmits<{ close:[]; saved:[] }>()
const session = useSessionStore()
const form = ref({ ...props.task, cronExpression:props.task.intervalMs ? '' : props.task.cronExpression })
const { busy, perform } = useRecordAction()
const fields = computed<FormField[]>(() => [
  { key:'scheduleMode', label:t('operations.schedule.mode'), kind:'select', required:true,
    options:dictionaryChoices(session.dicts.task_schedule_mode) },
  form.value.scheduleMode === 'INTERVAL'
    ? {key:'intervalMs', label:t('operations.schedule.intervalMs'), kind:'integer', required:true, min:1000, max:86400000}
    : {key:'cronExpression', label:t('operations.schedule.cron'), required:true, max:120,
        help:describeCron(form.value.cronExpression) || t('operations.schedule.fields') + ' · ' + t('wave.cron'),
        validate:v => validCron(String(v)) ? '' : t('operations.schedule.invalidCron')},
  { key:'misfirePolicy', label:t('operations.schedule.policy'), kind:'select', required:true,
    options:dictionaryChoices(session.dicts.task_misfire_policy) },
  { key:'remark', label:t('platform.remark'), kind:'textarea', max:500 },
])
function save() {
  void perform(async () => {
    await request('/ops/tasks/' + props.task.id + '/schedule',{ method:'PUT', body:scheduleInput(form.value) })
    emit('saved')
  })
}
</script>
<template>
  <DynamicFormDialog v-model="form" open :pending="busy" :fields="fields" :title="t('operations.schedule.editor',{task:task.name})"
    @close="emit('close')" @submit="save" />
</template>
