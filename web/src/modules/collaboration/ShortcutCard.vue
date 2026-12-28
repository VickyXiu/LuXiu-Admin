<script setup lang="ts">
import { computed, ref } from 'vue'
import { ElButton, ElIcon, ElOption } from 'element-plus'
import { ArrowDown, ArrowUp, Check, Close, Setting } from '@element-plus/icons-vue'
import { PageDialog } from '../../components/PageOverlays'
import AdaptiveSelect from '../../components/AdaptiveSelect'
import { contextMenu } from '../../layout/contextMenu'
import { destinations } from '../../layout/navigation'
import { usePageGuard } from '../../hooks/workspaceState'
import { confirmFormClose } from '../../hooks/useUnsavedForm'
import { request } from '../../utils/apiClient'
import { useSessionStore } from '../identity/stores/sessionStore'
import { t } from '../localization/messages'
import type { Shortcut } from './model'
import { useRequestError } from '../../hooks/useRequestError'

const showRequestError = useRequestError()

const props = defineProps<{ shortcuts: Shortcut[] }>()
const emit = defineEmits<{ saved: [shortcuts: Shortcut[]] }>()
const session = useSessionStore()
const options = computed(() => {
  const menu = contextMenu(session.menus, !!session.tenant?.isPlatform, session.allowed)
  return new Map(destinations(menu).filter(item => item.code && item.path !== '/home').map(item => [item.code!, item]))
})
const codes = computed(() => props.shortcuts.filter(s => options.value.get(s.code)?.path === s.routePath).map(s => s.code))
const draft = ref<string[]>([])
const editing = ref(false)
const saving = ref(false)
const dirty = () => editing.value && JSON.stringify(draft.value) !== JSON.stringify(codes.value)
usePageGuard(dirty, () => saving.value)
async function cancel() {
  if (await confirmFormClose(dirty(), saving.value)) editing.value = false
}
function move(index: number, by: number) {
  const [code] = draft.value.splice(index, 1)
  draft.value.splice(index + by, 0, code)
}
async function save() {
  if (saving.value || !dirty()) return
  saving.value = true
  try {
    const effective = await request<Shortcut[]>('/workbench/shortcuts', { method: 'PUT', body: { menuCodes: draft.value } })
    emit('saved', effective)
    editing.value = false
  } catch (e) { showRequestError(e) }
  finally { saving.value = false }
}
</script>
<template>
  <section class="panel shortcuts">
    <header>
      <h2>{{ t('dashboard.shortcuts') }}</h2>
      <el-button v-if="options.size" :icon="Setting" link type="primary" @click="draft = [...codes]; editing = true">{{ t('dashboard.configure') }}</el-button>
    </header>
    <nav v-if="codes.length" :aria-label="t('dashboard.shortcuts')">
      <router-link v-for="code in codes" :key="code" :to="options.get(code)!.path!">
        <el-icon><component :is="options.get(code)!.icon" /></el-icon><span :title="options.get(code)!.label">{{ options.get(code)!.label }}</span>
      </router-link>
    </nav>
    <p v-else-if="options.size" class="muted">{{ t('workbench.addShortcuts') }}</p>
    <p v-if="![...options.values()].some(item => item.path !== '/messages')" class="muted">{{ t('dashboard.noRole') }}</p>
  </section>
  <PageDialog v-model="editing" :before-close="cancel" :title="t('dashboard.shortcuts')" width="min(520px,94vw)">
    <AdaptiveSelect v-model="draft" multiple filterable :aria-label="t('dashboard.shortcuts')" :disabled="saving">
      <el-option v-for="[code, item] in options" :key="code" :label="item.label" :value="code" />
    </AdaptiveSelect>
    <div v-for="(code, i) in draft" :key="code" class="order-row">
      <span>{{ options.get(code)?.label }}</span>
      <el-button :disabled="saving || !i" :icon="ArrowUp" :aria-label="t('table.moveUp',{ name: options.get(code)?.label })" @click="move(i,-1)">{{ t('common.moveUp') }}</el-button>
      <el-button :disabled="saving || i === draft.length - 1" :icon="ArrowDown" :aria-label="t('table.moveDown',{ name: options.get(code)?.label })" @click="move(i,1)">{{ t('common.moveDown') }}</el-button>
    </div>
    <template #footer>
      <el-button :icon="Close" :disabled="saving" @click="cancel">{{ t('common.cancel') }}</el-button>
      <el-button :icon="Check" type="primary" :disabled="!dirty()" :loading="saving" @click="save">{{ t('common.save') }}</el-button>
    </template>
  </PageDialog>
</template>
<style scoped>
.shortcuts { padding:var(--panel-inset) }
header { display:flex; flex-wrap:wrap; align-items:center; justify-content:space-between; gap:8px; margin-bottom:var(--gap) }
h2 { font-size:15px }
header .el-button { color:var(--work-link); font-size:13px }
nav { display:grid; grid-template-columns:repeat(3,minmax(0,1fr)); gap:7px }
nav a {
  display:flex; flex-direction:column; align-items:center; justify-content:center; gap:4px; min-width:0;
  padding:calc(8px + var(--density-step)) 4px; font-size:13px; font-weight:500; color:var(--ink);
  background:var(--sub); border:1px solid transparent; border-radius:10px;
  transition:border-color var(--motion-fast), background var(--motion-fast);
}
nav a:is(:hover,:focus-visible) { background:var(--hover); border-color:var(--accent); text-decoration:none }
nav a span { text-align:center; max-width:100%; line-height:1.35; overflow-wrap:anywhere }
nav .el-icon {
  flex:none; width:30px; height:30px; border-radius:9px; font-size:18px; color:var(--work-link);
  background:color-mix(in srgb,var(--accent) 10%,var(--panel));
}
nav + p, p + p { margin-top:8px }
.order-row { display:flex; flex-wrap:wrap; gap:6px; align-items:center; padding-top:8px }
.order-row .el-button { padding-inline:7px; font-size:13px }
.order-row > span { flex:1 1 90px; min-width:0; overflow-wrap:anywhere }
</style>
