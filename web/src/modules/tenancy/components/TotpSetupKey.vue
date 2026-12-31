<script setup lang="ts">
import { defineAsyncComponent, ref } from 'vue'
import { useClipboard } from '@vueuse/core'
import { Button as TButton, MessagePlugin } from 'tdesign-vue-next'
import { FileCopyIcon } from 'tdesign-icons-vue-next'
import { t } from '../../configuration/composables/messageStore'

const QrCodeCanvas = defineAsyncComponent(() => import('../../../components/QrCodeCanvas.vue'))
const props = defineProps<{ secret: string; uri: string }>()
const failed = ref(false)
// 剪贴板状态与二维码均只属于这一次设置。关闭或过期时随组件卸载。
const { copy } = useClipboard({ legacy: true })
async function copyKey() {
  try {
    await copy(props.secret)
    MessagePlugin.success(t('common.copied'))
  } catch {
    MessagePlugin.warning(t('credentials.copyManually'))
  }
}
</script>

<template>
  <section class="grid min-w-0 gap-2">
    <p class="muted">{{ t('identity.account.totpScan') }}</p>
    <QrCodeCanvas v-if="!failed" class="justify-self-center" :value="uri" :label="t('identity.account.totpSetup')" @error="failed = true" />
    <div class="flex flex-wrap items-center gap-2">
      <span>{{ t('identity.account.totpManualKey') }}</span>
      <t-button variant="text" theme="primary" size="small" @click="copyKey">
        <template #icon><FileCopyIcon /></template>{{ t('common.copy') }}
      </t-button>
    </div>
    <code class="min-w-0 select-all wrap-anywhere">{{ secret }}</code>
  </section>
</template>
