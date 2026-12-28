<script setup lang="ts">
import { ElTabs, ElTabPane } from 'element-plus'
import { t } from '../localization/messages'
import { userTab } from './resources'

defineProps<{ users: boolean; fields: string[] }>()
const tab = defineModel<string>({ required: true })
</script>

<template>
  <el-tabs v-if="users" v-model="tab" class="full-line account-tabs">
    <el-tab-pane v-for="name in ['profile','access']" :key="name" :name="name"
      :label="t(name === 'profile' ? 'editor.userProfile' : 'editor.userAccess')">
      <div class="form-grid directory-fields">
        <slot :keys="fields.filter(key => userTab(key) === name)" />
      </div>
    </el-tab-pane>
  </el-tabs>
  <slot v-else :keys="fields" />
</template>

<style scoped>
.account-tabs :deep(.el-tabs__header) { position:sticky; top:-16px; z-index:3; background:var(--panel) }
.account-tabs :deep(.el-tabs__content) { padding:2px }
.account-tabs .directory-fields { grid-template-columns:repeat(2,minmax(0,1fr)) }
@media(max-width:620px) {
  .account-tabs .directory-fields { grid-template-columns:minmax(0,1fr) }
  .account-tabs :deep(.el-tabs__item) { font-size:13px; padding-inline:8px }
}
</style>
