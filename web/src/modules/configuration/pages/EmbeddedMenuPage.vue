<script setup lang="ts">
import { computed } from 'vue'
import { contextMenu } from '../../../layout/contextMenu'
import { destinations } from '../../../layout/navigation'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../composables/messageStore'

const props = defineProps<{ id:string }>()
const session = useSessionStore()
const item = computed(() => destinations(contextMenu(session.menus,session.isSuperAdmin,session.allowed))
  .find(row => row.path === '/external/' + props.id && row.frameUrl))
</script>
<template>
  <iframe v-if="item" :key="item.path" :title="item.label" :src="item.frameUrl" referrerpolicy="no-referrer" sandbox="allow-scripts allow-forms" />
  <p v-else class="panel panel-body" role="alert">{{ t('menus.unavailable') }}</p>
</template>
<style scoped>
iframe { display:block; width:100%; height:calc(100dvh - 150px); border:0 }
</style>
