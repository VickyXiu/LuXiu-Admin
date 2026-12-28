import type { FormField } from '../../components/DynamicFormDialog.vue'
import { t } from '../localization/messages'
import type { Business } from '../collaboration/model'
import type * as V1 from '../../types/v1.generated'

type Fields<T> = { [P in keyof T]-?: NonNullable<T[P]> }
export type RuleInput = Fields<Omit<V1.RuleInput, 'webhookUrl'>> & { webhookUrl?: string }
export type Rule = RuleInput & Fields<Pick<V1.NotificationRule, 'hasWebhookUrl'>> & { businessType: Business }
export type DeliveryTest = Fields<Pick<V1.DeliveryTest,'businessType'>> & { results: Fields<V1.ChannelResult>[] }

export function ruleDraft(row: Rule): RuleInput {
  const { enabled, inboxEnabled, emailEnabled, webhookEnabled, workdayStartHour, workdayEndHour,
    reminderEnabled, reminderIntervalMinutes, dailyReminderLimit, timeZoneId, version } = row
  return { enabled, inboxEnabled, emailEnabled, webhookEnabled, webhookUrl: '', workdayStartHour,
    workdayEndHour, reminderEnabled, reminderIntervalMinutes, dailyReminderLimit, timeZoneId, version }
}

export function ruleFields(draft: RuleInput, configured: boolean): FormField[] {
  const toggle = (key: keyof RuleInput, label: string): FormField => ({ key, label:t(label), kind:'switch' })
  const number = (key: keyof RuleInput, min: number, max: number): FormField =>
    ({ key, kind:'integer', label:t('notificationRules.' + key), min, max, required:true })
  return [
    toggle('enabled','common.enable'),
    toggle('inboxEnabled','notificationRules.INBOX'),
    toggle('emailEnabled','notificationRules.EMAIL'),
    { ...toggle('webhookEnabled','notificationRules.WEBHOOK'),
      validate: () => draft.inboxEnabled || draft.emailEnabled || draft.webhookEnabled ? '' : t('notificationRules.choose') },
    { key:'webhookUrl', kind:'password', max:2048, label:t('notificationRules.url'),
      required:draft.webhookEnabled && !configured, placeholder:configured ? t('space.keep') : undefined,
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
      validate: () => draft.workdayStartHour < draft.workdayEndHour ? '' : t('notificationRules.hoursInvalid') },
    number('reminderIntervalMinutes',30,1440),
    number('dailyReminderLimit',1,10),
    toggle('reminderEnabled','notificationRules.reminderEnabled'),
  ]
}
