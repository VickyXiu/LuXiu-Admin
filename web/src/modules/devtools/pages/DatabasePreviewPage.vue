<script setup lang="ts">
import { Tickets, View } from '@element-plus/icons-vue'
import { computed, ref } from 'vue'
import { ElButton, ElAlert } from 'element-plus'
import { useSnapshot, onPageVisit } from '../../collaboration/activity'
import { useSessionStore } from '../../identity/stores/sessionStore'
import { t } from '../../localization/messages'
import type { GeneratorStatus } from '../../../types/v1.generated'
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
  <ListQueryError :error="error" retryable @retry="load()" />
  <template v-if="data?.enabled && !error">
    <div v-if="manage" class="toolbar">
      <el-button :icon="Tickets" :type="quick ? 'default' : 'primary'" @click="quick = false">{{ t('wave.catalog') }}</el-button>
      <el-button :icon="View" :type="quick ? 'primary' : 'default'" @click="quick = true">{{ t('wave.quick') }}</el-button>
    </div>
    <GeneratorCatalog v-if="manage && !quick" />
    <QuickPreview v-else />
  </template>
  <p v-else-if="loading">{{ t('common.loading') }}</p>
  <el-alert v-else-if="!error" :closable="false" type="warning" :title="t('devtools.codegen.disabled')" :description="t('devtools.codegen.disabledHint')" />
</template>
