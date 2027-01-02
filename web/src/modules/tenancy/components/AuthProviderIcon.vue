<script lang="ts">
export const providerIcons = {
  WECOM: 'tdesign:logo-wecom',
  DINGTALK: 'ri:dingding-fill',
  FEISHU: 'icon-park-outline:new-lark',
  OIDC: 'simple-icons:openid',
  LDAP: 'ri:organization-chart',
} as const
</script>

<script setup lang="ts">
import { computed } from 'vue'
import OfflineIcon from '../../../components/icons/OfflineIcon.vue'

const props = defineProps<{ type?: string | null }>()
const name = computed(() => props.type && Object.hasOwn(providerIcons, props.type)
  ? providerIcons[props.type as keyof typeof providerIcons] : undefined)
</script>

<template>
  <OfflineIcon v-if="name" :name="name" class="provider-icon" :data-provider="type" aria-hidden="true" />
</template>

<style scoped>
.provider-icon { width:1.25em; height:1.25em; flex:none; vertical-align:middle }
.provider-icon[data-provider="WECOM"] { color:var(--provider-wecom) }
.provider-icon[data-provider="FEISHU"] { color:var(--provider-feishu) }
.provider-icon[data-provider="DINGTALK"] { color:var(--provider-dingtalk) }
.provider-icon[data-provider="OIDC"] { color:var(--provider-oidc) }
</style>
