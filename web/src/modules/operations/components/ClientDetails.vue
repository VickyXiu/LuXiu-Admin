<script setup lang="ts">
import { t } from '../../configuration/composables/messageStore'
import type { OnlineUser } from '../../../types/v1.generated'
import { sessionClientLabels } from '../model/logPresentation'
import ClientValue from './ClientValue.vue'
import SessionIp from './SessionIp.vue'

defineProps<{ client: Pick<OnlineUser, keyof typeof sessionClientLabels | 'sid'>; online?: boolean }>()
</script>

<template>
  <dl class="client-details">
    <template v-for="(label, field) in sessionClientLabels" :key="field">
      <div v-if="online || field !== 'ip'" :class="{ 'col-span-full': field === 'ip' }">
        <dt>{{ t(label) }}</dt>
        <dd>
          <SessionIp v-if="field === 'ip'" :client="client" />
          <ClientValue v-else :client="client" :field="field" />
        </dd>
      </div>
    </template>
  </dl>
</template>

<style scoped>
.client-details {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 12px 20px;
  margin-block: 12px;
  padding: 16px 16px;
  background: var(--hover);
  border: 1px solid var(--border);
  border-radius: 8px;
  line-height: 1.5;
}
dt { color: var(--muted); font-size: var(--td-font-size-body-small); }
dd { margin: 4px 0 0; color: var(--ink); font-size: var(--td-font-size-body-medium); font-weight: 500; }
@media (max-width: 540px) {
  .client-details { grid-template-columns: 1fr; gap: 12px; padding: 12px; }
  .client-details > div { display: grid; grid-template-columns: 36% minmax(0, 1fr); gap: 8px; align-items: baseline; }
  dd { margin: 0; }
}
</style>
