<script setup lang="ts">
import { Button as TButton, HeadMenu as THeadMenu, Dropdown as TDropdown } from 'tdesign-vue-next'
import { confirmAction } from '../components/confirmAction'
import { h, computed, ref, watch, watchEffect } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { ChevronDownIcon as ArrowDown, AppIcon, FullscreenIcon as FullScreen, LockOnIcon as Lock, MenuIcon as MenuIcon, RefreshIcon as RefreshRight, FullscreenExitIcon as ScaleToOriginal, LogoutIcon as SwitchButton, UserIcon as User } from 'tdesign-icons-vue-next'
import AccountAvatar from '../components/AccountAvatar.vue'
import AppearanceControls from '../components/AppearanceControls.vue'
import BrandLogo from '../components/BrandLogo.vue'
import BrandWatermark from '../components/BrandWatermark.vue'
import { useSessionStore } from '../modules/tenancy/composables/sessionStore'
import { useFullscreen, useMediaQuery } from '@vueuse/core'
import { useMotionDisabled } from '../appearance/motion'
import WorkspacePreferences from './WorkspacePreferences.vue'
import ScreenLock from './ScreenLock.vue'
import TopMenuItems from './TopMenuItems.vue'
import { visitMenu, activeTrail, pageTitle, personalItem, destinations, type MenuNode } from './navigation'
import { contextMenu, fallbackMenu } from './contextMenu'
import { cachePage, useWorkspaceTabs } from './useWorkspaceTabs'
import WorkspacePage from './WorkspacePage.vue'
import { options, useWorkspaceOptions, type WorkspaceOptions } from './useWorkspaceOptions'
import WorkspaceSidebar from './WorkspaceSidebar.vue'
import WorkspaceTabs from './WorkspaceTabs.vue'
import PageFinder from './PageFinder.vue'
import { useRecentPages } from './useRecentPages'
import TenantSwitcher from './TenantSwitcher.vue'
import InboxLink from '../modules/collaboration/components/InboxLink.vue'
import PendingBar from '../modules/collaboration/components/PendingBar.vue'
import { useRealtimeHub } from '../modules/collaboration/composables/useRealtimeHub'
import { provideActivity } from '../modules/collaboration/composables/useActivity'
import './workspace.css'
import { localeState, t } from '../modules/configuration/composables/localeStore'
import { activeLanguages, applyLanguage } from '../modules/configuration/composables/activeLanguagesStore'
import { CollapseVertical, ExpandVertical, Globe, LineHeight, Palette } from '../components/icons/offlineIcons'
import { useRequestError } from '../hooks/useRequestError'

const showRequestError = useRequestError()

const route = useRoute()
const router = useRouter()
const session = useSessionStore()
useRealtimeHub(provideActivity())
const who = computed(() => session.current)
const menuOpen = ref(false)
const restricted = computed(() => !!who.value?.mustChangePassword)
const preferencesOpen = ref(false)
const { preferences, reset, update } = useWorkspaceOptions()
const motionDisabled = useMotionDisabled()
const animatePage = computed(() => !motionDisabled.value && preferences.pageTransition !== 'none')
const densityIcons = { COMPACT: CollapseVertical, DEFAULT: LineHeight, RELAXED: ExpandVertical }
function selectDensity(tableDensity: WorkspaceOptions['tableDensity']) {
  if (tableDensity !== preferences.tableDensity) update({ tableDensity })
}
function toggleMenu() {
  update({ sidebarCollapsed:!preferences.sidebarCollapsed })
}
const mobile = useMediaQuery('(max-width: 900px)')
const { isFullscreen, isSupported, toggle: toggleFullscreen } = useFullscreen()
const fullscreenLabel = computed(() => t(isFullscreen.value ? 'workspace.exitFullscreen' : 'workspace.fullscreen'))
const accountName = computed(() => who.value?.realName || who.value?.account || t('common.account'))
const identity = computed(() => session.isSystem ? t('workspace.platform') : session.tenant?.name)
const menu = computed(() => session.menuUnavailable
  ? fallbackMenu(session.isSuperAdmin, session.allowed)
  : contextMenu(session.menus, session.isSuperAdmin, session.allowed))
const retrying = ref(false)
async function retryMenus() {
  if (retrying.value) return
  retrying.value = true
  try { await session.reloadMenus() } catch (e) { showRequestError(e) }
  finally { retrying.value = false }
}
const pages = computed(() => [...menu.value, personalItem()])
const links = computed(() => destinations(pages.value))
const find = (path: string): MenuNode | undefined => links.value.find(node => node.path === path)
const menuPath = computed(() => route.path === '/reports' && find(route.fullPath) ? route.fullPath : route.path)
const { recent, clearRecent } = useRecentPages(links, menuPath)
const crumbs = computed(() => {
  const trail = activeTrail(pages.value, menuPath.value)
  const title = pageTitle(route.meta)
  if (title && trail.at(-1)?.path !== menuPath.value) {
    trail.push({ key: route.path, label: title, icon: route.meta.navigationIcon ?? AppIcon })
  }
  return trail
})
const { tabs, current, navigate, act, confirm, scope, maximized } = useWorkspaceTabs(find, () =>
  restricted.value ? [] : ['/home', ...links.value.flatMap(node => node.affixTab && node.path && node.path !== '/home' ? [node.path] : [])])
const top = computed(() => !restricted.value && !mobile.value && preferences.layoutMode !== 'SIDE')
const mixed = computed(() => top.value && preferences.layoutMode === 'MIX')
const selectedGroup = ref('')
const primary = computed(() => menu.value.find(node => node.key === selectedGroup.value) ?? crumbs.value[0])
const sidebarNodes = computed(() => mixed.value ? primary.value?.children ?? [] : menu.value)
const sidebar = computed(() => !restricted.value && !maximized.value && (!top.value || mixed.value && sidebarNodes.value.length > 0))
function chooseTop(item: MenuNode) {
  selectedGroup.value = item.children ? item.key : ''
  visitMenu(item, navigate)
}
watch([menuPath,scope,top,mixed], () => { selectedGroup.value = '' })
const lockKey = computed(() => who.value ? 'luxiu:lock:' + JSON.stringify([who.value.userId,who.value.tenant.id]) : '')
const locked = ref(false)
watch(lockKey, (key, previous) => {
  if (previous && !key && session.loggingOut) unlock(previous)
  preferencesOpen.value = false
  locked.value = false
  try { locked.value = !!key && sessionStorage.getItem(key) === '1' } catch { /* In-memory only */ }
}, { immediate:true, flush:'sync' })
function lock() {
  if (!lockKey.value || session.switching || session.loggingOut) return
  locked.value = true
  try { sessionStorage.setItem(lockKey.value,'1') } catch { /* In-memory only */ }
}
function unlock(key: string) {
  try { sessionStorage.removeItem(key) } catch { /* In-memory only */ }
  if (key === lockKey.value) locked.value = false
}
watchEffect(() => {
  if (route.meta.titleKey) document.title = [find(menuPath.value)?.label || t(route.meta.titleKey), session.brand.title].join(' · ')
})
const leaving = ref(false)
async function logout(language?: string, all = false) {
  if (leaving.value || session.loggingOut || session.switching || !who.value) return
  if (language && (language === localeState.code || !activeLanguages.value.some(item => item.code === language))) return
  const epoch = session.epoch
  leaving.value = true
  try {
    if (all) await confirmAction(t('wave.logoutAll'), t('workspace.logoutAll'), t('common.logout'))
    if (language) {
      await confirmAction(t('workspace.languageSignOut'), t('common.language'), t('common.logout'))
    }
    if (epoch !== session.epoch || !await confirm() || epoch !== session.epoch) return
    const mode = all || who.value.logoutMode === 'ALL' ? 'ALL' : 'CURRENT'
    if (!await session.logout(mode, language)) return
    if (language) applyLanguage(language)
    await router.replace('/login')
  } catch (error) { showRequestError(error) }
  finally { leaving.value = false }
}
const languageMenu = computed(() => activeLanguages.value.map(item => ({
  content:item.name, value:item.code, prefixIcon:() => h(Globe), disabled:localeState.code === item.code,
})))
const densityMenu = computed(() => options.tableDensity.map(value => ({
  value, content:t('workspace.' + value), active:value === preferences.tableDensity,
  prefixIcon:() => h(densityIcons[value]), onClick:() => selectDensity(value),
})))
const accountMenu = computed(() => [
  ...restricted.value ? [] : [
    { content:t('common.account'), prefixIcon:() => h(User), onClick:() => navigate('/account') },
    { content:t('workspace.lock'), prefixIcon:() => h(Lock), onClick:lock },
    ...['BOTH','ALL'].includes(who.value!.logoutMode) ? [
      { content:t('workspace.logoutAll'), prefixIcon:() => h(SwitchButton), disabled:leaving.value, onClick:() => logout(undefined,true) },
    ] : [],
  ],
  ...restricted.value || who.value?.logoutMode !== 'ALL' ? [
    { content:t('common.logout'), prefixIcon:() => h(SwitchButton), disabled:leaving.value, onClick:() => logout() },
  ] : [],
])
</script>

<template>
  <div v-if="who" :key="session.epoch" class="workspace" :class="{ 'workspace-rail': preferences.sidebarCollapsed && !mobile, 'workspace-plain': restricted, 'no-sidebar': !sidebar, 'is-maximized':maximized }"
    :data-tab-style="preferences.tabStyle" :data-width="preferences.contentWidth">
      <header v-show="!maximized" class="workspace-header flex min-w-0 items-center bg-surface">
        <BrandLogo v-if="restricted || !mobile" v-bind="session.brand" />
        <template v-if="!restricted">
          <t-button variant="text" v-if="mobile" class="icon-button open-navigation" :aria-label="t('workspace.open')"
            :aria-expanded="menuOpen" @click="menuOpen = true"><template #icon><component :is="MenuIcon" /></template></t-button>
          <template v-if="top">
            <t-head-menu class="top-navigation" :aria-label="t('workspace.navigation')"
              :value="mixed ? primary?.key : menuPath">
              <TopMenuItems v-for="node in menu" :key="node.key" :nodes="[node]" :mixed="mixed" @choose="chooseTop" />
            </t-head-menu>
          </template>
          <nav v-else class="workspace-breadcrumb" :aria-label="t('workspace.breadcrumb')" :title="crumbs.map(item => item.label).join(' / ')">
            <span v-for="(item, index) in crumbs" :key="item.key" class="crumb"
              :aria-current="index === crumbs.length - 1 ? 'page' : undefined">
              <component :is="item.icon" aria-hidden="true" />
              <span>{{ item.label }}</span>
            </span>
          </nav>
        </template>
        <div class="workspace-tools min-w-0">
          <PageFinder v-if="who && !restricted" :key="scope" :menu="pages" :recent="recent"
            @navigate="navigate" @clear-recent="clearRecent" />
          <t-button v-if="!restricted && !mobile && isSupported" variant="text" class="icon-button fullscreen-trigger"
            :aria-label="fullscreenLabel" :title="fullscreenLabel"
            :aria-pressed="isFullscreen" @click="toggleFullscreen().catch(showRequestError)"><template #icon><component :is="isFullscreen ? ScaleToOriginal : FullScreen" /></template></t-button>
          <InboxLink v-if="!restricted" :key="'inbox:' + scope" />
          <TenantSwitcher v-if="!restricted && !session.actingTenant" :confirm="confirm" />
          <t-dropdown max-column-width="var(--lx-dropdown-width)" trigger="click" :options="languageMenu" :disabled="leaving" @click="item => logout(String(item.value))">
            <t-button variant="text" class="icon-button" :title="t('common.language')" :aria-label="t('common.language')"><template #icon><component :is="Globe" /></template></t-button>
          </t-dropdown>
          <t-dropdown max-column-width="var(--lx-dropdown-width)" v-if="!restricted" trigger="click" placement="bottom-right" :options="densityMenu"
            :disabled="leaving || session.switching" >
            <t-button variant="text" class="icon-button density-trigger"
              :title="t('workspace.tableDensity')" :aria-label="t('workspace.tableDensity')"
              :aria-description="t('workspace.' + preferences.tableDensity)"><template #icon><component :is="LineHeight" /></template></t-button>
          </t-dropdown>
          <AppearanceControls v-if="!restricted">
            <template #trigger>
              <t-button variant="text" class="icon-button preference-trigger" aria-haspopup="dialog"
                :aria-expanded="preferencesOpen" :aria-label="t('workspace.preferences')" :title="t('workspace.preferences')"
                @click="preferencesOpen=true"><template #icon><component :is="Palette" /></template></t-button>
            </template>
          </AppearanceControls>
          <span class="account-separator" aria-hidden="true" />
          <t-dropdown max-column-width="var(--lx-dropdown-width)" trigger="click" placement="bottom-right" :options="accountMenu">
            <template #panelTopContent><div class="profile-identity"><b>{{ accountName }}</b><small>{{ identity }}</small></div></template>
            <t-button variant="text" class="account-toggle" :title="identity + ' · ' + accountName" :aria-label="t('workspace.profile')">
              <AccountAvatar :name="accountName" :url="who.avatar" unified />
              <span class="account-name">{{ accountName }}</span><ArrowDown aria-hidden="true" />
            </t-button>
          </t-dropdown>
        </div>
      </header>
    <WorkspaceSidebar v-if="sidebar" :dark="preferences.darkSidebar" :key="scope" v-model:showing="menuOpen" :brand="session.brand" :nodes="sidebarNodes" home="/home" :rail="preferences.sidebarCollapsed" :path="menuPath" :mobile="mobile" @toggle="toggleMenu" @navigate="navigate" />
    <div class="workspace-main" :data-workspace-scroll="mobile ? undefined : ''">
      <div class="workspace-top">
      <TenantSwitcher v-if="!restricted && session.actingTenant" :confirm="confirm" />
      <WorkspaceTabs v-if="!restricted" :tabs="tabs" :active="current" :maximized="maximized" @act="act" @select="navigate" />
      <div v-if="session.menuUnavailable && !restricted" class="inline-actions" role="status">
        {{ t('workspace.menuFallback') }}
        <t-button variant="text" :disabled="retrying" @click="retryMenus"><template #icon><component :is="RefreshRight" /></template>{{ t('common.retry') }}</t-button>
      </div>
      <PendingBar v-if="!restricted" v-show="!maximized" />
      </div>
      <main id="workspace-content" class="content" tabindex="-1">
        <template v-for="tab in tabs" :key="tab.serial">
          <Transition :name="preferences.pageTransition" mode="out-in" :css="animatePage" :appear="tab === current">
            <KeepAlive v-if="cachePage(tab)">
              <WorkspacePage v-if="tab === current || tab.mounting" :hidden="tab !== current" :tab="tab" />
            </KeepAlive>
            <WorkspacePage v-else-if="tab === current" :tab="tab" />
          </Transition>
        </template>
      </main>
    </div>
    <WorkspacePreferences v-if="!restricted" v-model="preferencesOpen" :preferences="preferences" @change="update" @reset="reset" />
    <Teleport to="body">
      <Transition name="screen-lock" appear>
        <ScreenLock v-if="locked" :key="lockKey" :storage-key="lockKey" @unlocked="unlock" />
      </Transition>
    </Teleport>
    <BrandWatermark fullscreen class="workspace-watermark" :user="session.current" :text="session.tenant?.watermark" />
  </div>
</template>
