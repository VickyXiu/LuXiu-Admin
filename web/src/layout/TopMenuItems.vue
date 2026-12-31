<script lang="ts">
import { defineComponent, h, type PropType, type VNode } from 'vue'
import { HeadMenu, MenuItem, Submenu } from 'tdesign-vue-next'
import { t } from '../modules/configuration/composables/localeStore'
import { activeTrail, type MenuNode } from './navigation'
import MenuBadge from './MenuBadge.vue'

export default defineComponent({
  props: {
    nodes: { type: Array as PropType<MenuNode[]>, required: true },
    path: { type: String, required: true },
  },
  emits: { choose: (_item: MenuNode) => true },
  setup(props, { emit }) {
    // HeadMenu 根据插槽中每个 Submenu / MenuItem 的实际宽度折入「更多」。
    function item(node: MenuNode): VNode {
      const title = () => [
        h(node.icon, { class: 'nav-symbol', 'aria-hidden': true }),
        h('span', node.label),
        h(MenuBadge, { node }),
      ]
      const key = { key: node.key, value: node.key }
      return node.children
        ? h(Submenu, key, { title, default: () => node.children?.map(item) })
        : h(MenuItem, { ...key, onClick: () => emit('choose', node) }, title)
    }
    return () => h(HeadMenu, {
      class: 'top-navigation', 'aria-label': t('workspace.navigation'), expandType: 'popup',
      value: activeTrail(props.nodes, props.path).at(-1)?.key ?? props.path,
    }, () => props.nodes.map(item))
  },
})
</script>
