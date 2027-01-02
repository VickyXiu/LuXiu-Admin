<script setup lang="ts">
import AdaptiveSelect from '../../../components/AdaptiveSelect'
import { PageDialog } from '../../../components/PageOverlays'
import { Button as TButton, Option as TOption } from 'tdesign-vue-next'
import { computed, ref } from 'vue'
import { ArrowDownIcon as ArrowDown, ArrowUpIcon as ArrowUp, CheckIcon as Check, CloseIcon as Close, SettingIcon as Setting } from 'tdesign-icons-vue-next'
import { contextMenu } from '../../../layout/contextMenu'
import { destinations } from '../../../layout/navigation'
import { usePageGuard } from '../../../hooks/workspaceState'
import { confirmFormClose } from '../../../hooks/useUnsavedForm'
import { request } from '../../../utils/apiClient'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'
import type { Shortcut } from '../model/collaboration'
import { useRequestError } from '../../../hooks/useRequestError'

const showRequestError = useRequestError()

const props = defineProps<{ shortcuts: Shortcut[] }>()
const emit = defineEmits<{ saved: [shortcuts: Shortcut[]] }>()
const session = useSessionStore()
const options = computed(() => {
  const menu = contextMenu(session.menus, session.isSuperAdmin, session.allowed)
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
      <t-button v-if="options.size" variant="text" theme="primary" @click="draft = [...codes]; editing = true"><template #icon><component :is="Setting" /></template>{{ t('dashboard.configure') }}</t-button>
    </header>
    <nav v-if="codes.length" :aria-label="t('dashboard.shortcuts')">
      <router-link v-for="code in codes" :key="code" :to="options.get(code)!.path!">
        <span class="shortcut-icon" aria-hidden="true"><component :is="options.get(code)!.icon" /></span><span :title="options.get(code)!.label">{{ options.get(code)!.label }}</span>
      </router-link>
    </nav>
    <p v-else-if="options.size" class="muted">{{ t('workbench.addShortcuts') }}</p>
    <p v-if="![...options.values()].some(item => item.path !== '/messages')" class="muted">{{ t('dashboard.noRole') }}</p>
  </section>
  <PageDialog :model-value="editing" @close="cancel" :title="t('dashboard.shortcuts')" width="min(520px,94vw)">
    <AdaptiveSelect v-model="draft" multiple filterable :aria-label="t('dashboard.shortcuts')" :disabled="saving">
      <t-option v-for="[code, item] in options" :key="code" :label="item.label" :value="code" />
    </AdaptiveSelect>
    <TransitionGroup name="shortcut-order">
      <div v-for="(code, i) in draft" :key="code" class="order-row">
        <span>{{ options.get(code)?.label }}</span>
        <t-button :disabled="saving || !i" :aria-label="t('table.moveUp',{ name: options.get(code)?.label })" @click="move(i,-1)" variant="outline" theme="default"><template #icon><component :is="ArrowUp" /></template>{{ t('common.moveUp') }}</t-button>
        <t-button :disabled="saving || i === draft.length - 1" :aria-label="t('table.moveDown',{ name: options.get(code)?.label })" @click="move(i,1)" variant="outline" theme="default"><template #icon><component :is="ArrowDown" /></template>{{ t('common.moveDown') }}</t-button>
      </div>
    </TransitionGroup>
    <template #footer>
      <t-button :disabled="saving" @click="cancel" variant="outline" theme="default"><template #icon><component :is="Close" /></template>{{ t('common.cancel') }}</t-button>
      <t-button theme="primary" :disabled="!dirty()" :loading="saving" @click="save"><template #icon><component :is="Check" /></template>{{ t('common.save') }}</t-button>
    </template>
  </PageDialog>
</template>
<style scoped>
.shortcuts { padding:var(--panel-inset) }
header { display:flex; flex-wrap:wrap; align-items:center; justify-content:space-between; gap:8px; margin-bottom:var(--gap) }
h2 { font-size:var(--font-emphasis) }
header .t-button { padding:4px 8px; margin-inline-end:-8px; color:var(--work-link); font-size:var(--td-font-size-body-small) }
nav { display:grid; grid-template-columns:repeat(3,minmax(0,1fr)); gap:8px }
nav a {
  display:flex; flex-direction:column; align-items:center; justify-content:center; gap:4px; min-width:0;
  padding:calc(8px + var(--density-step)) 4px; font-size:var(--td-font-size-body-small); font-weight:500; color:var(--ink);
  background:var(--sub); border:1px solid transparent; border-radius:8px;
  transition:border-color var(--motion-fast), background var(--motion-fast);
}
nav a:is(:hover,:focus-visible) { background:var(--hover); border-color:var(--accent); text-decoration:none }
nav a span { text-align:center; max-width:100%; line-height:1.35; overflow-wrap:anywhere }
.shortcut-icon {
  display:grid; place-items:center; flex:none; width:32px; height:32px; border-radius:8px; font-size:18px; color:var(--work-link);
  background:color-mix(in srgb,var(--accent) 10%,var(--panel));
}
.shortcut-icon :deep(svg) { width:1em; height:1em }
.shortcut-order-move { transition:transform var(--motion-fold) var(--ease-standard) }
nav + p, p + p { margin-top:8px }
.order-row { display:flex; flex-wrap:wrap; gap:8px; align-items:center; padding-top:8px }
.order-row .t-button { padding-inline:8px; font-size:var(--td-font-size-body-small) }
.order-row > span { flex:1 1 92px; min-width:0; overflow-wrap:anywhere }
</style>
