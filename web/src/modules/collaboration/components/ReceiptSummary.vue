<script setup lang="ts">
import { computed } from 'vue'
import { receiptRate, type Counts } from '../model/collaboration'
import { t } from '../../configuration/composables/messageStore'
const props = defineProps<{ counts: Counts }>()
const rate = computed(() => receiptRate(props.counts))
</script>
<template>
  <span>{{ t('notice.received', { count: counts.confirmedCount }) }}<template v-if="rate != null"> / {{ counts.expectedReceiptCount }} · {{ t('notice.rate', { rate }) }}</template></span>
</template>
