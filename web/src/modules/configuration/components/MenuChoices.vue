<script setup lang="ts">
import TableEmpty from '../../../components/TableEmpty.vue'
import { Button as TButton, Checkbox as TCheckbox, Switch as TSwitch, EnhancedTable as TEnhancedTable } from 'tdesign-vue-next'
import { computed, h, inject, ref, watch } from 'vue'
import { useTableWidths } from '../../../hooks/useTableWidths'
import { ChevronRightIcon as ArrowRight, CheckCircleIcon as CircleCheck, MinusCircleIcon as Remove, SearchIcon as Search } from 'tdesign-icons-vue-next'
import ClearableInput from '../../../components/ClearableInput.vue'
import TreeExpansionActions from '../../../components/TreeExpansionActions.vue'
import { branchKeys, filterBranches, useTreeExpansion } from '../../../components/treeExpansion'
import type { Menu } from '../../tenancy/composables/sessionStore'
import { t } from '../composables/messageStore'
import { menuTitle } from '../../../layout/contextMenu'
import { tableStripeKey } from '../../../hooks/workspaceState'
import MenuTypeBadge from './MenuTypeBadge.vue'

const stripe = inject(tableStripeKey, null)

const props = defineProps<{ menus: Menu[]; disabled?: boolean }>()
const selected = defineModel<string[]>({ required:true })
const checked = computed(() => new Set(selected.value))
const keyword = ref('')
const showCodes = ref(true)
const search = computed(() => keyword.value.trim().toLowerCase())
const index = computed(() => {
  const nodes = new Map<string, { node:Menu; parents:string[]; subtree:string[] }>()
  function visit(node:Menu, parents:string[]):string[] {
    const subtree = [node.id, ...(node.children ?? []).flatMap(c => visit(c,[...parents,node.id]))]
    nodes.set(node.id,{ node,parents,subtree })
    return subtree
  }
  props.menus.forEach(node => visit(node,[]))
  return nodes
})
const missing = computed(() => selected.value.filter(id => !index.value.has(id)))
const filtered = computed(() => search.value ? filterBranches(props.menus, item =>
  [menuTitle(item),item.permissionCode,item.code].some(v => v?.toLowerCase().includes(search.value)), true) : props.menus)
// 按钮始终与所属页面同一行，展开状态只控制下级导航。
interface MenuRow { id:string; item:Menu; actions:Menu[]; children?:MenuRow[] }
function groupActions(items: Menu[]): MenuRow[] {
  return items.map(item => {
    const children = item.children ?? []
    const branches = groupActions(children.filter(child => child.menuType !== 'BUTTON'))
    return { id:item.id, item, actions:children.filter(child => child.menuType === 'BUTTON'),
      children:branches.length ? branches : undefined }
  })
}
const tree = computed(() => groupActions(filtered.value))
const branches = computed(() => branchKeys(tree.value, row => row.item.id))
const { expanded, active } = useTreeExpansion(search, branches)
watch(() => props.menus, () => {
  const open = new Set<string>()
  for (const id of checked.value) index.value.get(id)?.parents.forEach(key => open.add(key))
  if (!open.size && branches.value.length) open.add(branches.value[0])
  expanded.value = open
}, { immediate:true })
// 与下方容器查询一致，窄屏已上下叠放，只有双列时才提供拖拽。
const choices = ref<HTMLElement>()
const { width, resizedWidths } = useTableWidths(choices)
const resizable = computed(() => width.value > 640)
const columns = computed(() => {
  const minWidth = 260
  const resize = { minWidth, maxWidth: Math.max(minWidth, Math.floor(width.value) - minWidth) }
  return [
    // 仅锁定树列，按钮列始终填充剩余空间，不把弹窗撑宽。
    { colKey:'navigation', title:t('permissions.navigation'), width:resizedWidths.value?.navigation ?? '33%', minWidth, resize },
    { colKey:'buttons', title:() => h(MenuTypeBadge, { type:'BUTTON' }), resize },
  ]
})
const expandedKeys = computed(() => [...active.value])
function allChecked(actions:Menu[]) {
  return actions.every(action => checked.value.has(action.id))
}
const selection = computed(() => new Map([...index.value].map(([id, { node, subtree }]) => {
  const group = node.menuType === 'GROUP'
  const count = subtree.filter(key => checked.value.has(key)).length
  return [id, {
    checkbox: {
      modelValue: group ? count === subtree.length : checked.value.has(id),
      indeterminate: group && count > 0 && count < subtree.length,
    },
    summary: subtree.length > 1 ? `${count}/${subtree.length}` : '',
  }]
})))
function toggle(item:Menu, value:boolean, actions?:Menu[]) {
  if (props.disabled) return
  const { parents,subtree } = index.value.get(item.id)!
  const ids = new Set(checked.value)
  // 模块全选，页面可只授访问权。移除时以原树为准，含折叠和搜索隐藏的动作。
  if (value) {
    for (const id of item.menuType === 'GROUP' ? subtree : [item.id]) ids.add(id)
    for (const id of parents) ids.add(id)
    actions?.forEach(action => ids.add(action.id))
  } else if (actions) {
    // 批量操作仅影响此行可见按钮，清空按钮不撤销页面访问权。
    actions.forEach(action => ids.delete(action.id))
  } else {
    for (const id of subtree) ids.delete(id)
    for (const id of [...parents].reverse()) {
      const parent = index.value.get(id)!
      if (parent.node.menuType === 'GROUP' && !parent.subtree.some(key => key !== id && ids.has(key))) ids.delete(id)
    }
  }
  selected.value = [...ids]
}
</script>
<template>
  <section ref="choices" class="menu-choices grid grid-cols-1 gap-3" :aria-label="t('space.menuIds')">
    <div class="choice-toolbar flex flex-wrap items-center gap-x-4 gap-y-2">
      <strong aria-live="polite">{{ t('platform.selected',{ count:selected.length }) }}</strong>
      <TreeExpansionActions v-model="active" :branches="branches" />
      <div class="code-toggle flex flex-wrap items-center gap-2">
        <span>{{ t('permissions.showCodes') }}</span>
        <t-switch role="switch" :aria-checked="!!showCodes" v-model="showCodes" :aria-label="t('permissions.showCodes')" />
      </div>
      <ClearableInput v-model="keyword" class="choice-search" :prefix-icon="Search"
        :placeholder="t('roles.searchPermissions')" :aria-label="t('roles.searchPermissions')" @keydown.enter.prevent />
    </div>
    <Transition name="form-feedback">
      <div v-if="missing.length" class="missing" role="alert">
        {{ t('roles.unavailable') }} · {{ missing.length }}
      </div>
    </Transition>
    <div class="choices" :aria-label="t('space.menuIds')">
      <t-enhanced-table row-key="id" :resizable="resizable" :stripe="stripe ?? false" :data="tree" :columns="columns" :tree="{ indent:12 }"
        @column-resize-change="resizedWidths = $event.columnsWidth"
        :expanded-tree-nodes="expandedKeys" @expanded-tree-nodes-change="active = new Set($event.map(String))"
        :rowspan-and-colspan="({ row, colIndex }) => !colIndex && row.item.menuType === 'GROUP' ? { colspan:2 } : {}"
        :row-class-name="({ row }) => row.item.menuType === 'GROUP' ? 'menu-group' : ''">
        <template #empty><TableEmpty :text="t('permissions.none')" /></template>
        <template #treeExpandAndFoldIcon="{ row, type }">
          <button type="button" class="branch" :aria-expanded="type === 'fold'"
            :aria-label="t('facet.toggle',{name:menuTitle(row.item)})"><ArrowRight /></button>
        </template>
        <template #navigation="{ row: { item } }">
          <div class="node">
            <t-checkbox v-bind="selection.get(item.id)?.checkbox"
              :disabled="disabled || (!!search && item.menuType === 'GROUP')"
              :data-menu-id="item.id" @change="toggle(item, !!$event)">
              <MenuTypeBadge :type="item.menuType" />
              <span class="choice-text">
                <span>{{ menuTitle(item) }} <small v-if="item.superAdminOnly">{{ t('menus.superAdminOnly') }}</small></span>
                <code v-if="showCodes" dir="ltr">{{ item.permissionCode || item.code }}</code>
              </span>
            </t-checkbox>
            <span v-if="selection.get(item.id)?.summary" class="count">{{ selection.get(item.id)?.summary }}</span>
          </div>
        </template>
        <template #buttons="{ row: { item, actions } }">
          <div v-if="item.menuType !== 'GROUP'" class="action-cell">
            <template v-if="actions.length">
              <div class="pills flex min-w-0 flex-1 flex-wrap gap-2">
                <t-checkbox v-for="action in actions" :key="action.id" :data-menu-id="action.id"
                  class="action-pill" :disabled="disabled" :model-value="checked.has(action.id)"
                  @change="toggle(action, !!$event)">
                  <MenuTypeBadge type="BUTTON" />
                  <span class="choice-text">
                    <span>{{ menuTitle(action) }} <small v-if="action.superAdminOnly">{{ t('menus.superAdminOnly') }}</small></span>
                    <code v-if="showCodes" dir="ltr">{{ action.permissionCode || action.code }}</code>
                  </span>
                </t-checkbox>
              </div>
              <t-button theme="default" variant="text" class="row-batch" size="small"
                :disabled="disabled" :aria-label="menuTitle(item) + ' · ' + t(allChecked(actions) ? 'permissions.clearButtons' : 'permissions.selectButtons')"
                @click="toggle(item, !allChecked(actions), actions)"><template #icon><component :is="allChecked(actions) ? Remove : CircleCheck" /></template>
                {{ t(allChecked(actions) ? 'permissions.clearButtons' : 'permissions.selectButtons') }}
              </t-button>
            </template>
            <span v-else class="access-only">{{ t('permissions.noButtons') }}</span>
          </div>
        </template>
      </t-enhanced-table>
    </div>
  </section>
</template>

<style scoped>
.menu-choices {
  container-type: inline-size;
  color: var(--ink);
  font-size: var(--td-font-size-body-small);
  font-weight: 400;
}
.choice-toolbar strong { color: var(--accent); font-weight: 600; font-variant-numeric: tabular-nums; }
.code-toggle { margin-inline-start: auto; color: var(--text); }
.choice-search.t-input__wrap { flex: 0 1 290px; min-width: 0; }
.missing { color: var(--bad); overflow-wrap: anywhere; }
.choices {
  max-height: min(52dvh, 540px);
  overflow: auto;
  overscroll-behavior: contain;
  border: 1px solid var(--border);
  border-radius: 8px;
  background: var(--panel);
}
.page-dialog .choices { max-height: none; overflow: visible; }
.choices :deep(.t-table__content) { overflow:visible; }
.choices :deep(thead) { position:sticky; top:0; z-index:var(--layer-table-header); background:var(--sub); }
.choices :deep(th) { padding:calc(8px + var(--density-step)) 12px; font-weight:600; color:var(--text); }
.choices :deep(td) { padding:calc(12px + var(--density-step)) 12px; border-color:var(--hair); }
.choices :deep(td + td), .choices :deep(th + th) { border-inline-start:1px solid var(--hair); }
.choices :deep(.menu-group td) { background:color-mix(in srgb,var(--accent) 4%,var(--panel)); }
.choices :deep(.t-table__tree-leaf-node), .choices :deep(.t-table__tree-col), .action-cell, .node {
  display:flex; min-width:0; align-items:center;
}
.choices :deep(.t-table__tree-op-icon) { flex:0 0 24px; margin:0; }
.node { flex:1; gap:4px; }
.branch { display: grid; place-items: center; flex: 0 0 24px; height: 28px; color: var(--muted); border-radius: 6px; }
button.branch:hover { background: var(--hover); color: var(--accent); }
.branch svg { width: 16px; height: 16px; transition: transform var(--motion-fold) var(--ease-standard); }
[dir=rtl] .branch svg { transform: rotate(180deg); }
.branch[aria-expanded=true] svg { transform: rotate(90deg); }
.count { margin-inline-start: auto; padding-inline-start: 4px; color: var(--muted); font-size: var(--td-font-size-body-small); font-variant-numeric: tabular-nums; }
.choices .t-checkbox { max-width: 100%; min-width: 0; height: auto; min-height: var(--td-comp-size-m); margin: 0; white-space: normal; }
.choices :deep(.t-checkbox__label) {
  display: flex;
  align-items: center;
  gap: 8px;
  min-width: 0;
  padding-inline-start: 8px;
}
.node :deep(.t-checkbox__label) { flex-wrap: wrap; row-gap: 4px; }
.node .choice-text { min-width: min(76px, 100%); }
.choice-text {
  display: grid;
  grid-template-columns: minmax(0, 1fr);
  gap: 4px;
  min-width: 0;
  max-width: 100%;
  overflow-wrap: anywhere;
  color: var(--ink);
  font-size: var(--td-font-size-body-small);
  line-height: 1.4;
  font-weight: 500;
}
.choices :deep(.menu-group) .choice-text { font-weight: 600; }
.choice-text small { color: var(--warning); font-size: var(--td-font-size-body-small); font-weight: 500; }
.choice-text code { text-align: start; color: var(--muted); font: var(--td-font-size-body-small)/1.35 ui-monospace, Consolas, monospace; }
.action-cell { gap: 8px; }
.choices .action-pill {
  --td-brand-color: var(--check-success);
  padding: 4px 12px;
  border: 1px solid var(--border);
  border-radius: 24px;
  background: var(--panel);
}
.action-pill.t-is-checked {
  background: color-mix(in srgb, var(--tag-success) 10%, var(--panel));
  border-color: color-mix(in srgb, var(--tag-success) 64%, var(--panel));
}
.action-pill:not(.t-is-disabled):hover, .action-pill:focus-within {
  border-color: var(--tag-success);
  background: color-mix(in srgb, var(--tag-success) 14%, var(--panel));
}
.action-pill.t-is-checked .choice-text { color: var(--tag-success); font-weight: 600; }
.action-cell .row-batch { margin: 0; padding-inline: 4px; min-height: var(--td-comp-size-m); }
.row-batch:not(:disabled) { color: var(--tag-success); }
.row-batch:not(:disabled):is(:hover,:focus-visible) {
  background: color-mix(in srgb, var(--tag-success) 10%, var(--panel));
}
.access-only { color: var(--muted); }
@container (max-width: 850px) {
  .choice-search.t-input__wrap { flex-basis: 100%; }
}
@container (max-width: 640px) {
  .choice-toolbar { justify-content: space-between; gap: 8px 12px; }
  .code-toggle { order: 1; margin-inline-start: 0; }
  .choice-toolbar :deep(.tree-expansion) { order: 2; }
  .choice-search.t-input__wrap { order: 3; }
  .choices :deep(colgroup) { display:none; }
  .choices :deep(:is(table,thead,tbody,tr,th,td)) { display:block; min-width:0; width:100%; }
  .choices :deep(thead tr) { display:flex; justify-content:space-between; }
  .choices :deep(th) { width:auto; }
  .choices :deep(td:not(:last-child)) { border-bottom:0; }
  .choices :deep(td + td), .choices :deep(th + th) { border-inline-start:0; padding-block-start:0; }
  .choices :deep(.t-table__tree-leaf-node .t-table__tree-op-icon) { display:none; }
  .action-cell { flex-direction:column; align-items:stretch; }
  .pills { flex: auto; }
  .action-cell .row-batch { align-self: flex-end; }
}
</style>
