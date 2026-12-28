<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { ElButton, ElCheckbox, ElSwitch } from 'element-plus'
import { ArrowRight, CircleCheck, Remove, Search } from '@element-plus/icons-vue'
import ClearableInput from '../../components/ClearableInput.vue'
import TreeExpansionActions from '../../components/TreeExpansionActions.vue'
import { branchKeys, filterBranches, toggleBranch, useTreeExpansion } from '../../components/facetTree'
import type { Menu } from '../identity/stores/sessionStore'
import { t, listSeparator } from '../localization/messages'
import { menuTitle } from '../../layout/contextMenu'
import MenuTypeBadge from './MenuTypeBadge.vue'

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
interface MenuRow { item: Menu; actions: Menu[]; children: MenuRow[] }
function groupActions(items: Menu[]): MenuRow[] {
  return items.map(item => {
    const children = item.children ?? []
    return { item, actions: children.filter(child => child.menuType === 'BUTTON'),
      children: groupActions(children.filter(child => child.menuType !== 'BUTTON')) }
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
const rows = computed(() => {
  const result: (MenuRow & { depth:number; count:number; total:number; allActions:boolean })[] = []
  function visit(row:MenuRow, depth:number) {
    const { item, actions, children } = row
    const ids = index.value.get(item.id)!.subtree
    result.push({ ...row, depth, count:ids.filter(id => checked.value.has(id)).length, total:ids.length,
      allActions: actions.length > 0 && actions.every(action => checked.value.has(action.id)) })
    if (active.value.has(item.id)) children.forEach(child => visit(child, depth+1))
  }
  tree.value.forEach(row => visit(row,0))
  return result
})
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
  <section class="menu-choices" :aria-label="t('space.menuIds')">
    <div class="choice-toolbar">
      <strong aria-live="polite">{{ t('platform.selected',{ count:selected.length }) }}</strong>
      <TreeExpansionActions v-model="active" :branches="branches" />
      <div class="code-toggle">
        <span>{{ t('permissions.showCodes') }}</span>
        <el-switch v-model="showCodes" :aria-label="t('permissions.showCodes')" />
      </div>
      <ClearableInput v-model="keyword" class="choice-search" :prefix-icon="Search"
        :placeholder="t('roles.searchPermissions')" :aria-label="t('roles.searchPermissions')" @keydown.enter.prevent />
    </div>
    <Transition name="form-feedback">
      <div v-if="missing.length" class="missing" role="alert">
        {{ t('roles.unavailable') }} · {{ missing.join(listSeparator()) }}
      </div>
    </Transition>
    <div class="choices" role="table" :aria-label="t('space.menuIds')">
      <div class="matrix-row matrix-header" role="row">
        <div role="columnheader">{{ t('permissions.navigation') }}</div>
        <div role="columnheader"><MenuTypeBadge type="BUTTON" /></div>
      </div>
      <div v-if="!rows.length" class="empty" role="row">
        <div role="cell" aria-colspan="2">{{ t('permissions.none') }}</div>
      </div>
      <TransitionGroup name="tree-row">
        <div v-for="{item,depth,count,total,actions,children,allActions} in rows" :key="item.id"
          class="matrix-row" role="row" :class="{ group: item.menuType === 'GROUP' }">
          <div class="node" role="rowheader" :aria-colspan="item.menuType === 'GROUP' ? 2 : undefined"
            :style="{ '--depth': Math.min(depth,4) }">
            <button v-if="children.length" type="button" class="branch" :aria-expanded="active.has(item.id)"
              :aria-label="t('facet.toggle',{name:menuTitle(item)})" @click="toggleBranch(active,item.id)">
              <ArrowRight />
            </button>
            <span v-else class="branch" aria-hidden="true" />
            <el-checkbox :model-value="item.menuType === 'GROUP' ? count === total : checked.has(item.id)"
              :indeterminate="item.menuType === 'GROUP' && count > 0 && count < total"
              :disabled="disabled || (!!search && item.menuType === 'GROUP')"
              :data-menu-id="item.id" @change="toggle(item, !!$event)">
              <MenuTypeBadge :type="item.menuType" />
              <span class="choice-text">
                <span>{{ menuTitle(item) }} <small v-if="item.adminOnly">{{ t('permissions.adminOnly') }}</small></span>
                <code v-if="showCodes" dir="ltr">{{ item.permissionCode || item.code }}</code>
              </span>
            </el-checkbox>
            <span v-if="total > 1" class="count">{{ count }}/{{ total }}</span>
          </div>
          <div v-if="item.menuType !== 'GROUP'" class="action-cell" role="cell">
            <template v-if="actions.length">
              <div class="pills">
                <el-checkbox v-for="action in actions" :key="action.id" :data-menu-id="action.id"
                  class="action-pill" :disabled="disabled" :model-value="checked.has(action.id)"
                  @change="toggle(action, !!$event)">
                  <MenuTypeBadge type="BUTTON" :selected="checked.has(action.id)" />
                  <span class="choice-text">
                    <span>{{ menuTitle(action) }} <small v-if="action.adminOnly">{{ t('permissions.adminOnly') }}</small></span>
                    <code v-if="showCodes" dir="ltr">{{ action.permissionCode || action.code }}</code>
                  </span>
                </el-checkbox>
              </div>
              <el-button class="row-batch" text size="small" :icon="allActions ? Remove : CircleCheck"
                :disabled="disabled" :aria-label="menuTitle(item) + ' · ' + t(allActions ? 'permissions.clearButtons' : 'permissions.selectButtons')"
                @click="toggle(item, !allActions, actions)">
                {{ t(allActions ? 'permissions.clearButtons' : 'permissions.selectButtons') }}
              </el-button>
            </template>
            <span v-else class="access-only">{{ t('permissions.noButtons') }}</span>
          </div>
        </div>
      </TransitionGroup>
    </div>
  </section>
</template>

<style scoped>
.menu-choices {
  container-type: inline-size;
  display: grid;
  grid-template-columns: minmax(0, 1fr);
  gap: 10px;
  color: var(--ink);
  font-size: 13px;
  font-weight: 400;
  --sky-text: color-mix(in srgb, var(--menu-button-sky) 74%, var(--ink));
}
:root[data-mode="dark"] .menu-choices { --sky-text: color-mix(in srgb, var(--menu-button-sky) 48%, white); }
.choice-toolbar, .code-toggle { display: flex; align-items: center; flex-wrap: wrap; gap: 8px 14px; }
.choice-toolbar strong { color: var(--accent); font-weight: 650; font-variant-numeric: tabular-nums; }
.code-toggle { margin-inline-start: auto; gap: 7px; color: var(--text); }
.choice-search.el-input { flex: 0 1 290px; min-width: 0; }
.missing { color: var(--bad); overflow-wrap: anywhere; }
.choices {
  max-height: min(52dvh, 540px);
  overflow: auto;
  overscroll-behavior: contain;
  border: 1px solid var(--border);
  border-radius: 10px;
  background: var(--panel);
}
.matrix-row { display: grid; grid-template-columns: minmax(260px, 33%) minmax(0, 1fr); }
.matrix-row + .matrix-row { border-block-start: 1px solid var(--hair); }
.matrix-row > div { display: flex; min-width: 0; align-items: center; padding: calc(10px + var(--density-step)) 12px; }
.matrix-row > div + div { border-inline-start: 1px solid var(--hair); }
.matrix-header { position: sticky; top: 0; z-index: 2; background: var(--sub); color: var(--text); font-weight: 600; box-shadow: 0 1px var(--border); }
.matrix-header > div { padding-block: 8px; }
.group { background: color-mix(in srgb, var(--accent) 4%, var(--panel)); }
.group > .node { grid-column: 1/-1; padding-block: 7px; }
.matrix-row > .node { padding-inline-start: calc(5px + var(--depth) * 12px); gap: 4px; }
.branch { display: grid; place-items: center; flex: 0 0 24px; height: 26px; color: var(--muted); border-radius: 6px; }
button.branch:hover { background: var(--hover); color: var(--accent); }
.branch svg { width: 14px; height: 14px; transition: transform var(--motion-fold) var(--ease-standard); }
[dir=rtl] .branch svg { transform: rotate(180deg); }
.branch[aria-expanded=true] svg { transform: rotate(90deg); }
.count { margin-inline-start: auto; padding-inline-start: 3px; color: var(--muted); font-size: 12px; font-variant-numeric: tabular-nums; }
.choices .el-checkbox { max-width: 100%; min-width: 0; height: auto; min-height: 30px; margin: 0; white-space: normal; }
.choices :deep(.el-checkbox__label) {
  display: flex;
  align-items: center;
  gap: 7px;
  min-width: 0;
  padding-inline-start: 7px;
}
.node :deep(.el-checkbox__label) { flex-wrap: wrap; row-gap: 3px; }
.node .choice-text { min-width: min(76px, 100%); }
.choice-text {
  display: grid;
  grid-template-columns: minmax(0, 1fr);
  gap: 2px;
  min-width: 0;
  max-width: 100%;
  overflow-wrap: anywhere;
  color: var(--ink);
  font-size: 13px;
  line-height: 1.4;
  font-weight: 500;
}
.group .choice-text { font-weight: 650; }
.choice-text small { color: var(--warning); font-size: 12px; font-weight: 500; }
.choice-text code { text-align: start; color: var(--muted); font: 12px/1.35 ui-monospace, Consolas, monospace; }
.action-cell { gap: 8px; }
.pills { display: flex; flex: 1; flex-wrap: wrap; min-width: 0; gap: 7px; }
.choices .action-pill {
  padding: 6px 14px;
  border: 1px solid var(--border);
  border-radius: 24px;
  background: var(--panel);
  --action: var(--menu-button-sky);
  --lx-accent-border: var(--menu-button-sky);
  --lx-accent-ink: var(--menu-button-ink);
  --el-checkbox-input-border-color-hover: var(--menu-button-sky);
}
.action-pill:not(.is-disabled):hover, .action-pill:focus-within { border-color: var(--menu-button-sky); }
.action-pill.is-checked {
  background: color-mix(in srgb, var(--menu-button-sky) 8%, var(--panel));
  border-color: color-mix(in srgb, var(--menu-button-sky) 74%, var(--panel));
}
.action-pill.is-checked .choice-text { color: var(--sky-text); font-weight: 600; }
.action-cell .row-batch { margin: 0; padding-inline: 5px; min-height: 30px; }
.row-batch:not(:disabled) { color: var(--sky-text); }
.access-only, .empty { color: var(--muted); }
.empty { padding: 32px 12px; text-align: center; }
@container (max-width: 850px) {
  .choice-search.el-input { flex-basis: 100%; }
}
@container (max-width: 640px) {
  .choice-toolbar { justify-content: space-between; gap: 6px 10px; }
  .code-toggle { order: 1; margin-inline-start: 0; }
  .choice-toolbar :deep(.tree-expansion) { order: 2; }
  .choice-search.el-input { order: 3; }
  .matrix-row { grid-template-columns: minmax(0, 1fr); }
  .matrix-header { display: flex; justify-content: space-between; }
  .matrix-row > div + div { border: 0; }
  .matrix-row > .node { padding-inline-start: calc(4px + var(--depth) * 6px); }
  span.branch { display: none; }
  .matrix-row:not(.group) > .node { padding-inline-start: 12px; }
  .matrix-row > .action-cell { flex-direction: column; align-items: stretch; padding-block-start: 0; }
  .pills { flex: auto; }
  .action-cell .row-batch { align-self: flex-end; }
}
</style>
