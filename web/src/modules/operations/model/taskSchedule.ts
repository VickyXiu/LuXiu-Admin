import type { ScheduledTask, ScheduledTaskLog, ScheduleInput } from '../../../types/v1.generated'

import { CronExpressionParser } from 'cron-parser'
import cronstrue from 'cronstrue'
import 'cronstrue/locales/zh_CN'
import { isChineseLocale } from '../../configuration/composables/messageStore'

/** 只接受系统约定的数字六段子集，字段边界、步长和日历合法性交由解析器判断。 */
export function validCron(text:string) {
  const source = text.trim()
  if (text.length > 120 || source.split(/\s+/).length !== 6 ||
    !Array.from(source).every(char => '0123456789*/?,- '.includes(char))) return false
  try {
    CronExpressionParser.parse(source)
    return true
  } catch { return false }
}

export function describeCron(text?:string | null) {
  if (!text || !validCron(text)) return ''
  try {
    return cronstrue.toString(text.trim(), { locale:isChineseLocale() ? 'zh_CN' : 'en',
      use24HourTimeFormat:true, logicalAndDayFields:true })
  } catch { return '' }
}

export function scheduleInput(task:ScheduledTask): ScheduleInput {
  const { version, misfirePolicy, remark } = task
  return { version, misfirePolicy, remark, ...(task.scheduleMode === 'INTERVAL'
    ? { intervalMs:task.intervalMs } : { cronExpression:task.cronExpression?.trim() }) }
}
export function canRun(task:ScheduledTask) {
  return (task.status === 1 || task.status === 2) && task.canTrigger === true
}
export function retryCandidate(log:ScheduledTaskLog) {
  return log.taskCode === 'log_replay' && log.status === 'FAILED' && !!log.nodeId && !log.retryOfId && !log.retriedById
}
