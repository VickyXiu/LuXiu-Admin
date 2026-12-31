import type { FormField } from '../../../components/formRules'
import { binaryOptions, t } from '../../configuration/composables/messageStore'
import type * as V1 from '../../../types/v1.generated'

type Fields<T> = { [P in keyof T]-?: NonNullable<T[P]> }
export type Rule = V1.NotificationRuleView
type RuleInput = { -readonly [K in keyof V1.RuleInput]?: Rule[K] }
export type RuleDraft = RuleInput & { clearSavedUrl?:boolean }
export type DeliveryTest = Fields<Pick<V1.DeliveryTest,'businessType'>> & { results: Fields<V1.ChannelResult>[] }

export function ruleDraft(row: Rule): RuleDraft {
  const { enabled, inboxEnabled, emailEnabled, webhookEnabled, workdayStartHour, workdayEndHour,
    reminderEnabled, reminderIntervalMinutes, dailyReminderLimit, timeZoneId, version } = row
  return { enabled, inboxEnabled, emailEnabled, webhookEnabled, webhookUrl: '', workdayStartHour,
    workdayEndHour, reminderEnabled, reminderIntervalMinutes, dailyReminderLimit, timeZoneId, version }
}

export function ruleFields(draft: RuleDraft, configured: boolean, yesNo?: Parameters<typeof binaryOptions>[0]): FormField[] {
  const options = binaryOptions(yesNo, true, false)
  const toggle = (key: keyof RuleInput, label: string): FormField => ({ key, label:t(label), kind:'select', required:true, options })
  const number = (key: keyof RuleInput, min: number, max: number): FormField =>
    ({ key, kind:'integer', label:t('notificationRules.' + key), min, max, required:true })
  return [
    toggle('enabled','common.enable'),
    { ...toggle('inboxEnabled','notificationRules.INBOX'),
      validate: () => draft.clearSavedUrl && !draft.inboxEnabled && !draft.emailEnabled ? t('notificationRules.choose') : '' },
    toggle('emailEnabled','notificationRules.EMAIL'),
    { ...toggle('webhookEnabled','notificationRules.WEBHOOK'), disabled:draft.clearSavedUrl,
      validate: () => draft.inboxEnabled || draft.emailEnabled || draft.webhookEnabled ? '' : t('notificationRules.choose') },
    { key:'webhookUrl', kind:'url', max:2048, label:t('notificationRules.url'),
      disabled:draft.clearSavedUrl, required:draft.webhookEnabled === true && !configured, placeholder:configured ? t('space.keep') : undefined,
      validate: value => {
        try {
          const url = new URL(String(value))
          if (['http:', 'https:'].includes(url.protocol) && !url.username && !url.password && !url.hash && String(value).length <= 2048) return ''
        } catch { /* Show the field error below. */ }
        return t('notificationRules.urlInvalid')
      } },
    { key:'timeZoneId', label:t('common.timeZone'), max:64, required:true },
    number('workdayStartHour',0,24),
    { ...number('workdayEndHour',0,24),
      validate: () => draft.workdayStartHour == null || draft.workdayEndHour == null || draft.workdayStartHour < draft.workdayEndHour ? '' : t('notificationRules.hoursInvalid') },
    number('reminderIntervalMinutes',30,1440),
    number('dailyReminderLimit',1,10),
    toggle('reminderEnabled','notificationRules.reminderEnabled'),
  ]
}
