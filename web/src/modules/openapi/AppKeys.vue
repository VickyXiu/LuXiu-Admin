<script setup lang="ts">
import { Close, Key, RefreshRight } from '@element-plus/icons-vue'
import TableActionIcon from '../../components/TableActionIcon.vue'
import { computed, ref, shallowRef } from 'vue'
import { ElButton, ElTag, ElTableColumn } from 'element-plus'
import AdaptiveTable from '../../components/AdaptiveTable'
import { useLocalPagination } from '../../hooks/useLocalPagination'
import ListPagination from '../../components/ListPagination.vue'
import DynamicFormDialog, { type FormField } from '../../components/DynamicFormDialog.vue'
import { PageDialog } from '../../components/PageOverlays'
import ListQueryError from '../../components/ListQueryError.vue'
import { useRecordAction } from '../../hooks/useRecordAction'
import { request, type Row } from '../../utils/apiClient'
import { dateTime } from '../../utils/displayFormatters'
import type { ApplicationKey, IssuedKey, OpenApiApp } from '../../types/v1.generated'
import { useSessionStore } from '../identity/stores/sessionStore'
import { t } from '../localization/messages'
import { onPageVisit, useSnapshot } from '../collaboration/activity'
import { apps, utc } from './governance'

const props = defineProps<{ app:OpenApiApp; rotate?:boolean }>()
const emit = defineEmits<{ close:[]; changed:[]; issued:[secret:string, keyId?:string] }>()
const session = useSessionStore()
const manage = computed(() => session.allowed('openapi.manage'))
const { busy, perform } = useRecordAction()
const root = apps + '/' + props.app.id
const { data, error, loading, load } = useSnapshot<ApplicationKey[]>(root + '/keys')
const form = ref<Row>()
const failure = shallowRef<Error>()
const rotating = ref(false)
const previous = ref<string>()
const quickRotate = ref(!!props.rotate)
const transition = computed(() => data.value?.find(key => key.id === previous.value && !key.revokedAt && !expired(key)))
const expired = (key:ApplicationKey) => !!key.expiresAt && Date.parse(key.expiresAt) <= Date.now()
const fields = computed<FormField[]>(() => rotating.value ? [
  {key:'graceMinutes',label:t('wave.grace'),kind:'integer',min:0,max:10080,required:true,help:t('wave.graceHelp')},
] : [
  {key:'expiresAt',label:t('space.expireTime'),kind:'datetime',clearable:true,help:t('wave.keyHint')},
])
function edit(rotate:boolean) {
  if (!manage.value) return
  failure.value = undefined
  rotating.value = rotate
  form.value = rotate ? {graceMinutes:0} : {}
}
function closeEditor() {
  form.value = undefined
  if (quickRotate.value) emit('close')
}
function submit() {
  if (!manage.value || !form.value) return
  const { graceMinutes, expiresAt } = form.value
  void perform(async () => {
    try {
      if (rotating.value) {
        const oldId = data.value?.find(key => key.isPrimary)?.id ?? props.app.defaultKeyId
        const result = await request<OpenApiApp>(root + '/rotate-secret',{method:'POST',query:{graceMinutes}})
        previous.value = graceMinutes ? oldId ?? undefined : undefined
        if (graceMinutes) quickRotate.value = false
        if (result.appSecret) emit('issued',result.appSecret,result.defaultKeyId ?? undefined)
      } else {
        const result = await request<IssuedKey>(root + '/keys',{method:'POST',body:expiresAt ? {expiresAt:utc(expiresAt)} : {}})
        if (result.appSecret) emit('issued',result.appSecret,result.key?.id)
      }
      emit('changed')
      closeEditor()
      if (!quickRotate.value) await load()
    } catch (e) { failure.value = e as Error }
  })
}
function revoke(key:ApplicationKey) {
  if (!manage.value || key.revokedAt || !key.id) return
  void perform(async () => {
    await request(root + '/keys/' + key.id + '/revoke',{ method:'POST' })
    emit('changed')
    await load()
  }, t('wave.confirmRevoke',{id:key.id}))
}
if (quickRotate.value) edit(true)
onPageVisit(() => { if (!quickRotate.value) void load() })
const { visible, pagination } = useLocalPagination(() => data.value)
</script>
<template>
  <PageDialog v-if="!quickRotate" :model-value="true" :close-on-click-modal="!busy" :show-close="!busy" :close-on-press-escape="!busy" width="min(940px,96vw)" :title="app.name + ' · ' + t('wave.keys')" @close="emit('close')">
    <div class="toolbar">
      <span>{{ app.appKey }}</span>
      <el-button :icon="Key" v-if="manage" type="primary" :disabled="busy || loading" @click="edit(false)">{{ t('wave.keyIssue') }}</el-button>
      <el-button :icon="RefreshRight" v-if="manage" :disabled="busy || loading" @click="edit(true)">{{ t('integrations.rotate') }}</el-button>
    </div>
    <ListQueryError :error="error" retryable @retry="load()" />
    <p v-if="transition">{{ t('wave.graceUntil',{id:transition.id,time:dateTime(transition.expiresAt)}) }}</p>
    <p class="muted">{{ t('wave.graceHelp') }}</p>
    <AdaptiveTable :data="visible" row-key="id" data-card-below="760" :empty-text="t(loading ? 'common.loading' : 'common.noRecords')">
      <el-table-column prop="id" :label="t('wave.keyId')" min-width="174" />
      <el-table-column :label="t('common.status')" min-width="128"><template #default="{row}">
        <el-tag :type="row.revokedAt || expired(row) ? 'info' : row.isPrimary ? 'success' : 'primary'">
          {{ t(row.revokedAt ? 'wave.keyRevoked' : expired(row) ? 'wave.keyExpired' : row.isPrimary ? 'wave.primaryKey' : 'wave.secondary') }}
        </el-tag>
      </template></el-table-column>
      <el-table-column v-for="(label,field) in {createdAt:'common.createdAt',expiresAt:'space.expireTime',revokedAt:'openapi.revokedAt'}"
        :key="field" :label="t(label)" min-width="156"><template #default="{row}">{{ dateTime(row[field]) }}</template></el-table-column>
      <el-table-column v-if="manage" fixed="right" class-name="operation-column" :show-overflow-tooltip="false" :label="t('common.actions')" width="78">
        <template #default="{row}"><TableActionIcon action="revoke" :label="t('wave.revoke')" :disabled="busy || !!row.revokedAt" @click="revoke(row)" /></template>
      </el-table-column>
    </AdaptiveTable>
    <ListPagination jumper v-bind="pagination" />
    <template #footer><el-button :icon="Close" :disabled="busy" @click="emit('close')">{{ t('common.close') }}</el-button></template>
  </PageDialog>
  <DynamicFormDialog v-if="form" v-model="form" open :title="app.name + ' · ' + t(rotating ? 'integrations.rotate' : 'wave.keyIssue')"
    :fields="fields" :pending="busy" :error="failure" @close="closeEditor" @submit="submit" />
</template>
