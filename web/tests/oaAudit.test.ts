import { expect, it } from 'vitest'
import { actionLabel, resourceLabel, changeLabel, changeValue, taskLabel } from '../src/modules/operations/model/logPresentation'
import { localeState } from '../src/modules/configuration/composables/messageStore'
import { defaultTexts, translatableErrors } from '../src/modules/configuration/model/localeTexts'
import { englishFallbacks } from '../src/modules/configuration/model/englishFallbacks'
import { menuTitle } from '../src/layout/contextMenu'

const actions = [
  'LIST','DETAIL','CREATE','UPDATE','SETSTATUS','PUBLISH','VERSIONS','VERSIONDETAIL','DELETE','AVAILABLE','STARTFORM','FIELDS','OPTIONS',
  'START','WITHDRAW','REMIND','RESUBMIT','PRINT','APPROVE','REJECT','RETURNNODES','RETURN','TRANSFER','DELEGATE','ADDBEFORE','ADDAFTER',
  'REMOVESIGN','SENDCOPIES','COPIES','COPYDETAIL','READCOPY','AUTO_PASS','AUTO_DELEGATE','CC_READ','BRANCH','RESUME',
  'PREVIEWROUTE','CLONE','IMPORT','EXPORT','DELIVERIES','CLAIM','UNCLAIM','BATCHAPPROVE','EVIDENCE','COMMENT','COMMENTS',
  'FORCETRANSFER','FORCE_TRANSFER','TERMINATE','TERMINATED','JUMP','STATISTICS','AUTO_APPROVE','AUTO_REJECT','AUTO_SKIP',
  'TIMEOUT','ESCALATE','SUB_START','SUB_END','SUB_REJECT','ADD_BEFORE','ADD_AFTER','REMOVE_SIGN','CC',
]
const entities = ['OaDefinitions','OaInstances','OaTasks','OaDelegates','OaInstance','OaDefinition','OaVersion','OaNode','OaTask','OaRecord','OaCc','OaDelegate']
it.each(['zh-CN','en-US'])('localizes all OA controllers, entities, audit actions, permissions and errors in %s',code=>{
  const old = localeState.code
  try {
    localeState.code=code
    for(const key of actions) expect(actionLabel(key),key).not.toBe(key)
    expect(actionLabel('AUTO_SKIP')).toBe(code==='en-US'?'Auto-skipped (duplicate)':'自动去重跳过')
    expect(actionLabel('AUTO_SKIP')).not.toBe(actionLabel('AUTO_APPROVE'))
    expect(taskLabel('oa_sla')).not.toBe('oa_sla')
    for (const [field,value] of [['bindingMode','CUSTOM_ROUTE'],['eventType','TIMEOUT'],['status','DELIVERED'],['claimState','CLAIMED']]) {
      expect(changeLabel(field)).not.toBe(field)
      expect(changeValue(field,value)).not.toBe(value)
    }
    for(const key of [...entities,'OaComment','OaDelivery']) {
      expect(resourceLabel(key),key).not.toBe(key)
      expect(changeLabel(key,true),key).not.toBe(key)
    }
    const keys=Object.keys(translatableErrors).filter(key=>key.startsWith('error.OA_'))
    expect(keys).toHaveLength(28)
    const texts=code==='en-US'?englishFallbacks:defaultTexts
    for(const key of keys) expect(texts[key]).toBeTruthy()
    for(const key of Object.keys(texts).filter(key=>key.startsWith('menu.oa'))) {
      const builtIn={code:key.slice(5),title:defaultTexts[key],builtIn:true}
      expect(menuTitle(builtIn),key).toBe(texts[key])
      expect(menuTitle({...builtIn,title:'Custom'})).toBe('Custom')
    }
  } finally { localeState.code=old }
})
