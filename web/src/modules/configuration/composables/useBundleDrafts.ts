import { computed, ref, shallowReactive } from 'vue'
import type { LanguageBundle } from '../../../types/v1.generated'
import { displayError, request } from '../../../utils/apiClient'
import { t } from './messageStore'
import { hasChanges, type BundleLanguage } from '../model/bundleTerms'

export const bundlePath = (code: string) => '/languages/' + encodeURIComponent(code)
export const languageLabel = (language: BundleLanguage) =>
  language.name ? language.name + ' (' + language.code + ')' : language.code

// 草稿仅在本面板内共享。每个语种使用自己的版本，成功响应是完整的新快照。
export function useBundleDrafts(props: { code?: string; languageName?: string; languages?: BundleLanguage[] }) {
  const languages = computed<BundleLanguage[]>(() => props.languages?.length ? props.languages :
    [{ code: props.code!, name: props.languageName || '' }])
  const enabled = computed(() => languages.value.filter(lang => lang.active !== false))
  const primary = computed(() => enabled.value.find(lang => lang.code.toLowerCase() === 'zh-cn') ??
    enabled.value.find(lang => lang.isDefault) ?? enabled.value[0] ?? languages.value[0])
  const ordered = computed(() => {
    const first = primary.value
    const rest = languages.value.filter(lang => lang !== first && (lang.active !== false || lang.code === props.code))
    return [first, ...rest]
  })
  const drafts = shallowReactive(new Map<string, LanguageBundle>())
  const failures = shallowReactive(new Map<string, string>())
  const loading = ref(false)
  const failure = computed(() => [...failures].map(([code, reason]) => code + ' · ' + reason).join(' / '))
  const published = shallowReactive(new Map<string, LanguageBundle>())
  const unknown = shallowReactive(new Set<string>())
  const pending = computed(() => ordered.value.filter(({code}) => {
    const current = drafts.get(code)
    const live = published.get(code)
    return current?.version && live && !failures.has(code) && !unknown.has(code) && hasChanges(current,live)
  }))

  async function compare(code: string, snapshot: LanguageBundle) {
    if (!snapshot.publishedVersion) {
      published.set(code,{ texts:{}, overriddenKeys:[] })
      unknown.delete(code)
      return
    }
    if (published.get(code)?.publishedVersion === snapshot.publishedVersion && !unknown.has(code)) return
    try {
      const live = await request<LanguageBundle>(bundlePath(code) + '/bundle')
      published.set(code,live)
      unknown.delete(code)
    } catch {
      // 部分租户不能读取某语种的公开包；保留可用草稿，避免盲目发布。
      unknown.add(code)
    }
  }

  async function applyReset(code: string, result: LanguageBundle) {
    drafts.set(code, result)
    failures.delete(code)
    published.delete(code)
    await compare(code, result)
  }

  async function load(codes = ordered.value.map(lang => lang.code)) {
    if (loading.value) return
    loading.value = true
    const known = new Set(languages.value.map(lang => lang.code))
    for (const cache of [drafts, failures, published, unknown]) {
      for (const code of cache.keys()) if (!known.has(code)) cache.delete(code)
    }
    try {
      const results = await Promise.allSettled(codes.map(async code => {
        const snapshot = await request<LanguageBundle>(bundlePath(code) + '/draft')
        if ((snapshot.version ?? 0) >= (drafts.get(code)?.version ?? 0)) drafts.set(code, snapshot)
        failures.delete(code)
        if (ordered.value.some(lang => lang.code === code)) await compare(code,drafts.get(code)!)
      }))
      results.forEach((result, i) => {
        if (result.status === 'rejected') failures.set(codes[i], displayError(result.reason))
      })
    } finally { loading.value = false }
  }

  // 停用语种不参与覆盖率和常规加载，但全局查重和彻底删除也要包含其历史键。
  async function includeInactive() {
    const codes = languages.value.filter(lang => lang.active === false && lang.code !== props.code).map(lang => lang.code)
    if (codes.length) await load(codes)
    return !failures.size
  }

  async function write(code: string, texts: Record<string,string>) {
    const version = drafts.get(code)?.version
    if (version == null) throw new Error(t('bundle.incomplete'))
    const result = await request<LanguageBundle>(bundlePath(code) + '/draft', { method:'PUT', body:{ version, texts } })
    drafts.set(code, result)
  }
  function writeKey(key: string, updates: Map<string,string>) {
    return batch([...updates.keys()], code => write(code, { [key]: updates.get(code)! }))
  }

  function publish(codes: string[]) {
    return batch(codes, async code => {
      const version = drafts.get(code)!.version
      const result = await request<LanguageBundle>(bundlePath(code) + '/publish', { method:'POST', body:{ version } })
      drafts.set(code,result)
      published.set(code,result)
    })
  }

  async function batch(codes: string[], run: (code: string) => Promise<void>) {
    const successes: string[] = []
    const errors: string[] = []
    const results = await Promise.allSettled(codes.map(run))
    const conflicts: string[] = []
    results.forEach((result, i) => {
      const code = codes[i]
      if (result.status === 'fulfilled') successes.push(code)
      else {
        errors.push(code + ' · ' + displayError(result.reason))
        if (result.reason?.status === 409) conflicts.push(code)
      }
    })
    if (conflicts.length) await load(conflicts)
    return { successes, errors }
  }

  return { drafts, primary, ordered, loading, failure, load, writeKey, includeInactive, pending, publish, unknown, applyReset,
    retry: () => load([...new Set([...failures.keys(), ...unknown])]) }
}
