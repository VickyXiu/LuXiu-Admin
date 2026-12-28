<script setup lang="ts">
import { computed, watch } from 'vue'
import { Document } from '@element-plus/icons-vue'
import { Icon } from '@iconify/vue/offline'
import { customIcons } from './customIcons'
import { packFor, shellIcon } from './offlineIcons'

const props = defineProps<{ name: string }>()
const inline = computed(() => shellIcon(props.name))
const pack = computed(() => inline.value ? undefined : packFor(props.name))
watch(pack, current => { void current?.ensure() }, { immediate:true })
</script>

<template>
  <component v-if="customIcons.has(name)" :is="customIcons.get(name)" />
  <Icon v-else-if="inline" :icon="inline" />
  <Icon v-else-if="pack?.names.value" :icon="name"><Document /></Icon>
  <Document v-else />
</template>
