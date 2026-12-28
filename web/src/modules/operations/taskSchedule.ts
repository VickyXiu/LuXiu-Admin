import type { ScheduledTask, ScheduledTaskLog, ScheduleInput } from '../../types/v1.generated'

export function validCron(text:string) {
  const parts = text.trim().split(/ +/)
  return text.length <= 120 && parts.length === 6 &&
    [[0,59],[0,59],[0,23],[1,31],[1,12],[0,7]].every(([min,max],i) =>
      parts[i].split(',').every(part => {
        const match = /^(?:[?*]|(\d+)(?:-(\d+))?)(?:\/(\d+))?$/.exec(part)
        if (!match) return false
        const from = Number(match[1] ?? min)
        const end = Number(match[2] ?? max)
        const step = Number(match[3] ?? 1)
        return from >= min && from <= end && end <= max && step >= 1 && step <= max + 1
      }))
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
