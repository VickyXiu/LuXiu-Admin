/** 登录页和工作台共用当前浏览器的主题与明暗模式。 */
export const LOGIN_THEMES = ['red', 'amber', 'yellow', 'green', 'celadon', 'sky', 'purple'] as const
export type LoginTheme = typeof LOGIN_THEMES[number]
export type LoginMode = 'light' | 'dark'

export interface LoginAppearance {
  theme: LoginTheme
  mode: LoginMode
}

export const LOGIN_APPEARANCE_STORAGE_KEY = 'luxiu.login.appearance'
export const DEFAULT_LOGIN_APPEARANCE: Readonly<LoginAppearance> = { theme: 'red', mode: 'light' }

function isLoginTheme(value: unknown): value is LoginTheme {
  return typeof value === 'string' && LOGIN_THEMES.some((key) => key === value)
}

function normalizeAppearance(value: Partial<Record<keyof LoginAppearance, unknown>>): LoginAppearance {
  return isLoginTheme(value.theme) && isLoginMode(value.mode)
    ? { theme: value.theme, mode: value.mode }
    : { ...DEFAULT_LOGIN_APPEARANCE }
}

function isLoginMode(value: unknown): value is LoginMode {
  return value === 'light' || value === 'dark'
}

function resolveBrowserStorage(): Storage | null {
  try {
    return typeof window !== 'undefined' ? window.localStorage : null
  } catch {
    return null
  }
}

/** 读取浏览器中已保存的主题色与明暗偏好；首次访问、数据损坏或存储不可用时回退默认浅色朱砂绛红。 */
export function readLoginAppearance(storage?: Pick<Storage, 'getItem'> | null): LoginAppearance {
  const store = storage === undefined ? resolveBrowserStorage() : storage
  if (!store) return { ...DEFAULT_LOGIN_APPEARANCE }
  try {
    const raw = store.getItem(LOGIN_APPEARANCE_STORAGE_KEY)
    if (!raw) return { ...DEFAULT_LOGIN_APPEARANCE }
    const parsed = JSON.parse(raw) as Partial<Record<keyof LoginAppearance, unknown>> | null
    if (!parsed || typeof parsed !== 'object') return { ...DEFAULT_LOGIN_APPEARANCE }
    return normalizeAppearance(parsed)
  } catch {
    return { ...DEFAULT_LOGIN_APPEARANCE }
  }
}

/** 保存主题色与明暗偏好到当前浏览器；隐私模式或存储受限时静默忽略。 */
export function saveLoginAppearance(
  appearance: LoginAppearance,
  storage?: Pick<Storage, 'setItem'> | null,
): void {
  const store = storage === undefined ? resolveBrowserStorage() : storage
  if (!store) return
  try {
    const safe = normalizeAppearance(appearance)
    store.setItem(LOGIN_APPEARANCE_STORAGE_KEY, JSON.stringify(safe))
  } catch {
    /* ignore unavailable or quota-limited storage */
  }
}
