import { ref } from 'vue'
import { request, displayError } from '../../../utils/apiClient'
import { t } from '../../configuration/composables/messageStore'
import type { FileLimits } from '../../../types/v1.generated'

export function validateUpload(file: File, policy: FileLimits) {
  if (!file.size) return t('settings.emptyFile')
  if (!policy.maxFileBytes) return t('client.failed')
  if (file.size > policy.maxFileBytes) return t('files.tooLarge')
  const ext = file.name.includes('.') ? file.name.split('.').pop()!.toLowerCase() : ''
  const matches = (list?:string[] | null) => list?.some(item => item.toLowerCase() === ext)
  return matches(policy.blockedExtensions) || (policy.allowedExtensions?.length && !matches(policy.allowedExtensions))
    ? t('wave.extension') : ''
}

export function useUploadPolicy() {
  const limits = ref<FileLimits>()
  const error = ref('')
  const loading = ref(false)
  const progress = ref<number | null>()
  async function load() {
    if (loading.value) return
    loading.value = true
    error.value = ''
    limits.value = undefined
    try {
      const result = await request<FileLimits>('/files/limits')
      if (!result?.maxFileBytes) throw new Error(t('client.failed'))
      limits.value = result
    } catch (e) { error.value = displayError(e as Error) }
    finally { loading.value = false }
  }
  async function upload<T>(file:File, fields: {bizType?:string; bizId?:string}) {
    if (!limits.value) throw new Error(error.value || t('files.readLimits'))
    const failure = validateUpload(file,limits.value)
    if (failure) throw new Error(failure)
    const body = new FormData()
    body.append('file',file)
    if (fields.bizType) body.append('bizType',fields.bizType)
    if (fields.bizId) body.append('bizId',fields.bizId)
    progress.value = null
    try {
      return await request<T>('/files/upload',{method:'POST',body,onUploadProgress(loaded,total) {
        progress.value = total ? Math.min(100,Math.floor(100 * loaded / total)) : null
      }})
    } finally { progress.value = undefined }
  }
  return {limits,error,loading,progress,load,upload}
}
