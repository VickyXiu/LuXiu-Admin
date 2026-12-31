import { t } from '../modules/configuration/composables/localeStore'
import type { LoginTheme } from './preferences'

const themeKeys: Record<LoginTheme, string> = {
  red: 'identity.login.themeRed',
  amber: 'identity.login.themeAmber',
  yellow: 'identity.login.themeYellow',
  green: 'identity.login.themeGreen',
  celadon: 'identity.login.themeCeladon',
  sky: 'identity.login.themeSky',
  purple: 'identity.login.themePurple',
}

export function themeLabel(theme: LoginTheme) {
  return t(themeKeys[theme])
}
