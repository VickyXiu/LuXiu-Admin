<script setup lang="ts">
import { Alert as TAlert, Button as TButton } from 'tdesign-vue-next'
import { TicketIcon as Tickets, BrowseIcon as View } from 'tdesign-icons-vue-next'
import { computed, ref } from 'vue'
import { useSnapshot, onPageVisit } from '../../collaboration/composables/useActivity'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'
import type { GeneratorStatus } from '../../../types/v1.generated'
import PageHeader from '../../../components/PageHeader.vue'
import ListQueryError from '../../../components/ListQueryError.vue'
import GeneratorCatalog from '../components/GeneratorCatalog.vue'
import QuickPreview from '../components/QuickPreview.vue'

const session = useSessionStore()
const manage = computed(() => session.allowed('ops.manage'))
const { data, error, loading, load } = useSnapshot<GeneratorStatus>('/devtools/codegen/status')
const quick = ref(false)
onPageVisit(() => load())
</script>
<template>
  <PageHeader v-if="!data?.enabled || error" :title="t('devtools.codegen.title')" />
  <ListQueryError :error="error" retryable @retry="load()" />
  <template v-if="data?.enabled && !error">
    <component :is="manage && !quick ? GeneratorCatalog : QuickPreview">
      <template v-if="manage" #tabs>
        <nav class="page-section-tabs section-switcher" role="tablist" :aria-label="t('devtools.codegen.title')">
          <t-button role="tab" variant="text" :theme="quick ? 'default' : 'primary'" :aria-selected="!quick" @click="quick = false">
            <template #icon><Tickets /></template>{{ t('wave.catalog') }}
          </t-button>
          <t-button role="tab" variant="text" :theme="quick ? 'primary' : 'default'" :aria-selected="quick" @click="quick = true">
            <template #icon><View /></template>{{ t('wave.quick') }}
          </t-button>
        </nav>
      </template>
    </component>
  </template>
  <p v-else-if="loading">{{ t('common.loading') }}</p>
  <t-alert v-else-if="!error" theme="warning" :title="t('devtools.codegen.disabled')" :message="t('devtools.codegen.disabledHint')" />
</template>
