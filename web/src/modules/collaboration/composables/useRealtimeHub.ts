import { watch } from 'vue'
import { MessagePlugin } from 'tdesign-vue-next'
import { getAccessToken, readApiConfiguration } from '../../../utils/apiClient'
import { useSessionStore } from '../../tenancy/composables/sessionStore'
import { t } from '../../configuration/composables/messageStore'
import type { provideActivity } from './useActivity'

export async function buildConnection(endpoint: string, token: string) {
  const { HubConnectionBuilder, LogLevel } = await import('@microsoft/signalr')
  // Capture this connection's identity. A closing transport must never use the next tenant's token.
  return new HubConnectionBuilder()
    .withUrl(endpoint.replace(/\/api$/, '/hubs/realtime'), { accessTokenFactory: () => token, withCredentials: false })
    .configureLogging(LogLevel.None)
    .build()
}

type Hub = Pick<Awaited<ReturnType<typeof buildConnection>>, 'on'|'onclose'|'start'|'stop'>
type Factory = (endpoint: string, token: string) => Promise<Hub>

function unauthorized(error: unknown) {
  if (!error || typeof error !== 'object') return false
  if (('statusCode' in error && error.statusCode === 401) || ('status' in error && error.status === 401)) return true
  // SignalR wraps negotiation HttpErrors and only retains the HTTP status in the message.
  return error instanceof Error && /(?:^|\b(?:status(?: code)?|http)[:\s'"]+)401\b/i.test(error.message)
}

export function useRealtimeHub(activity: ReturnType<typeof provideActivity>,
  create: Factory | undefined = import.meta.env.MODE === 'test' ? undefined : buildConnection) {
  if (!create) return
  const newConnection: Factory = create
  const session = useSessionStore()
  const tenant = () => session.loggingOut || session.current?.mustChangePassword ? undefined : session.tenant?.id
  watch([tenant, getAccessToken, () => session.epoch], ([tenantId, token], _, cleanup) => {
    const { endpoint } = readApiConfiguration()
    if (!tenantId || !token || !endpoint) return
    let active = true
    let attempts = 0
    let timer: ReturnType<typeof setTimeout> | undefined
    let connection: Hub | undefined
    cleanup(() => {
      active = false
      clearTimeout(timer)
      void connection?.stop().catch(() => {})
    })
    // A single retry loop covers both initial negotiation errors and later disconnects.
    function disconnected(error?: unknown) {
      connection = undefined
      if (unauthorized(error)) {
        active = false
        clearTimeout(timer)
        return
      }
      if (!active || timer !== undefined) return
      timer = setTimeout(connect, Math.min(__LUXIU_HUB_RECONNECT_MAX_MS__, __LUXIU_RECONNECT_INITIAL_MS__ * 2 ** attempts++))
    }
    async function connect() {
      timer = undefined
      if (!active) return
      try {
        const hub = await newConnection(endpoint, token)
        if (!active) return
        connection = hub
        const current = () => active && hub === connection
        hub.on('forceLogout', payload => {
          if (!current()) return
          const reason = typeof payload?.reason === 'string' ? payload.reason.trim() : ''
          window.dispatchEvent(new Event('luxiu:expired'))
          MessagePlugin.warning(reason ? t('realtime.' + reason, {}, t('realtime.logout')) : t('realtime.logout'))
        })
        hub.on('notificationChanged', payload => {
          if (!current()) return
          const count = payload?.unreadCount
          activity.read(Number.isSafeInteger(count) && count >= 0 ? count : undefined)
        })
        hub.on('pendingChanged', payload => {
          if (current() && String(payload?.tenantId) === tenantId) activity.pending.value++
        })
        hub.onclose(error => {
          if (current()) disconnected(error)
        })
        await hub.start()
        // Initial reads may have finished before the hub joined its groups.
        if (current()) {
          attempts = 0
          activity.changed()
        }
      } catch (error) {
        disconnected(error)
      }
    }
    void connect()
  }, { immediate: true, flush: 'sync' })
}
