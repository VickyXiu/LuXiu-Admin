<script setup lang="ts">
import { UserIcon, SecuredIcon } from 'tdesign-icons-vue-next'
import { TabPanel as TTabPanel, Tabs as TTabs } from 'tdesign-vue-next'
import { t } from '../../configuration/composables/messageStore'
import { userTab } from '../model/resources'

defineProps<{ users: boolean; fields: string[] }>()
const tab = defineModel<string>({ required: true })
</script>

<template>
  <t-tabs v-if="users" v-model="tab" class="full-line account-tabs min-w-0">
    <t-tab-panel v-for="name in ['profile','access']" :key="name" :value="name" :destroy-on-hide="false">
      <template #label>
        <span class="inline-flex items-center gap-1" role="tab" :aria-selected="tab === name"
          tabindex="0" @keydown.enter.prevent="tab = name" @keydown.space.prevent="tab = name">
          <UserIcon v-if="name === 'profile'" aria-hidden="true" /><SecuredIcon v-else aria-hidden="true" />
          {{ t(name === 'profile' ? 'editor.userProfile' : 'editor.userAccess') }}
        </span>
      </template>
      <div class="form-grid directory-fields">
        <slot :keys="fields.filter(key => userTab(key) === name)" />
      </div>
    </t-tab-panel>
  </t-tabs>
  <slot v-else :keys="fields" />
</template>

<style scoped>
.account-tabs.t-tabs { overflow:visible }
.account-tabs :deep(.t-tabs__header) { position:sticky; top:calc(-1 * var(--panel-inset)); z-index:var(--layer-dialog-sticky); background:var(--panel) }
.account-tabs :deep(.t-tabs__content) { overflow:visible; padding-inline:4px; padding-block-end:4px }
.account-tabs :deep(.t-tabs__nav-item) { padding-inline: 4px }
.account-tabs .directory-fields { grid-template-columns:repeat(2,minmax(0,1fr)) }
@media(max-width:620px) {
  .account-tabs .directory-fields { grid-template-columns:minmax(0,1fr) }
  .account-tabs :deep(.t-tabs__nav-item) { font-size:var(--td-font-size-body-small); padding-inline:8px }
}
</style>
