import AdaptiveSelect from '../src/components/AdaptiveSelect'
import * as dialogs from '../src/components/confirmAction'
import { afterEach, beforeEach, expect, it, vi } from 'vitest'
import { DOMWrapper, enableAutoUnmount, flushPromises, mount } from '@vue/test-utils'
import { createPinia, getActivePinia, setActivePinia } from 'pinia'
import { MessagePlugin } from 'tdesign-vue-next'
import { request, type Row } from '../src/utils/apiClient'
import { useSessionStore, type Identity } from '../src/modules/tenancy/composables/sessionStore'
import { t } from '../src/modules/configuration/composables/messageStore'
import { oidcConfig, parseKeySet } from '../src/modules/configuration/model/oidcConfig'
import Providers from '../src/modules/configuration/pages/AuthProvidersPage.vue'
import Bindings from '../src/modules/tenancy/components/AccountBindings.vue'
import Callback from '../src/modules/tenancy/pages/OAuthCallbackPage.vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { clickAction } from './rowActions'

vi.mock('../src/utils/apiClient',async original=>({
  ...await original<typeof import('../src/utils/apiClient')>(),request:vi.fn(),
  readPaginationConfiguration:()=>({defaultSize:20,maxSize:100,sizes:[20,50,100]}),
}))
const api=vi.mocked(request as (url:string,options?:Row)=>Promise<unknown>)
const global={get plugins() { return [getActivePinia()!] }, stubs:{PageDialog:{template:'<div class="modal"><slot/><slot name="footer"/></div>'}}}
enableAutoUnmount(afterEach)
it('never shows numeric identifiers or missing external names as binding labels', async () => {
  const externalId = 'external-identity'
  const bindings = [undefined,'   ',externalId,'12345','external-885239092219973','  James  ']
    .map((externalName, i)=>({id:String(i),providerId:'2',providerType:'OIDC',externalId,externalName}))
  api.mockImplementation(async url=>url==='/account/bindings' ? bindings : {providers:[]})
  const view=mount(Bindings,{props:{tenantCode:'demo',disabled:false}})
  await flushPromises()
  expect(view.findAll('.binding > strong + span').map(el=>el.text())).toEqual(['—','—','—','—','—','James'])
})
beforeEach(()=>{
  setActivePinia(createPinia())
  api.mockReset()
  vi.stubGlobal('matchMedia',()=>({matches:false,addEventListener(){},removeEventListener(){}}))
  vi.spyOn(dialogs, 'confirmAction').mockResolvedValue(undefined)
  useSessionStore().current={userId:'1',tenantId:'1',isSuperAdmin:false,tenant:{id:'1'},permissions:['settings.manage']} as Identity
  useSessionStore().dicts = {
    auth_provider_type:[{value:'LDAP',label:'Directory service'}],
    yes_no:[{label:'Yes',value:1},{label:'No',value:2}],
    common_status:[{label:'Enabled',value:1},{label:'Disabled',value:2}],
  }
})
afterEach(()=>{vi.unstubAllGlobals();vi.restoreAllMocks();MessagePlugin.closeAll()})
const row={enabled:false,sortNo:0,providerType:'LDAP',name:'Office',code:'office',version:7,secret:'never-display',configJson:'{"host":"directory","baseDn":"dc=demo","userFilter":"(uid={account})","useSsl":false}',id:'2'}
it('creates, updates masked providers, checks connectivity, deletes by version and has no registration policy',async()=>{
  api.mockImplementation(async path=>path==='/auth-providers'?[row]:path.endsWith('test')?{ok:true,message:'OK'}:[])
  const view=mount(Providers,{global})
  await flushPromises()
  await view.get('.heading-actions button').trigger('click')
  await view.get('.modal form').trigger('submit')
  expect(view.get('[role=alert]').text()).toContain(t('authx.type'))
  view.get('.modal').getComponent({name:'AdaptiveSelect'}).vm.$emit('update:modelValue','LDAP')
  view.get('[data-field="sortNo"]').getComponent({name:'TInputNumber'}).vm.$emit('update:modelValue',0)
  await flushPromises()
  expect(view.findAll('.required')).toHaveLength(9)
  expect(view.findAll('.required').every(mark => mark.text() === '*' && mark.attributes('aria-hidden') === 'true')).toBe(true)
  expect(view.get('button[type=submit]').element.closest('form')).toBeNull()
  expect(view.get('button[type=submit]').attributes('form')).toBe(view.get('form').attributes('id'))
  for (const [key,value] of Object.entries({name:'Office',code:'office',host:'directory',baseDn:'dc=demo',userFilter:'(uid={account})'})) {
    await view.get('[data-field="'+key+'"] input').setValue(value)
  }
  for (const key of ['useSsl','enabled']) {
    await view.get('.modal form').trigger('submit')
    expect(view.findAll('[data-field]:has([role=alert])').map(field => field.attributes('data-field'))).toEqual([key])
    const field = view.get('[data-field="'+key+'"]')
    expect(field.element.lastElementChild?.contains(field.get('[role=alert]').element)).toBe(true)
    expect(api.mock.calls.some(([,opts])=>opts?.method==='POST')).toBe(false)
    await view.findAll('[data-field="'+key+'"] label.t-radio')[1].trigger('click')
  }
  await view.get('.modal form').trigger('submit')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/auth-providers',expect.objectContaining({method:'POST',body:expect.objectContaining({
    enabled:false, configJson:expect.stringContaining('"useSsl":false'),
  })}))
  await clickAction(view,t('common.edit'))
  expect(view.get<HTMLInputElement>('input[type=password]').element.value).toBe('')
  await view.get('.modal form').trigger('submit')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/auth-providers/2',{method:'PUT',body:expect.objectContaining({version:7,secret:''})})
  await view.get('.row-status-switch').trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/auth-providers/2',{method:'PUT',body:expect.objectContaining({version:7,enabled:true,secret:'',configJson:row.configJson})})
  await clickAction(view,t('authx.test'))
  expect(api).toHaveBeenCalledWith('/auth-providers/2/test',{method:'POST'})
  await clickAction(view,t('common.delete'))
  expect(api).toHaveBeenCalledWith('/auth-providers/2',{method:'DELETE',query:{version:7}})
  expect(view.find('[role=tab]').exists()).toBe(false)
})
const issuer='https://login.example.org'
const oidc={issuer, clientId:'portal',redirectUri:'https://hr.example.org/oauth/callback',scope:'openid profile'}
const publicKeys={keys:[{kty:'RSA',n:'modulus',e:'AQAB'},{kty:'EC',crv:'P-256',x:'public-x',y:'public-y'}]}
it('OIDC 发现模式仅提交有效字段，内网离线模式只提交公钥对象和指定端点',async()=>{
  const saved={...row,providerType:'OIDC',hasSecret:true,configJson:JSON.stringify({...oidc,metadataAddress:issuer+'/discovery',jwksUri:issuer+'/keys'})}
  api.mockImplementation(async url=>url==='/auth-providers'?[saved]:[])
  const view=mount(Providers,{global})
  await flushPromises()
  await clickAction(view,t('common.edit'))
  const submit=async()=>{await view.get('.modal form').trigger('submit');await flushPromises()}
  const body=()=>api.mock.calls.filter(([,opts])=>opts?.method==='PUT').at(-1)?.[1]?.body
  await view.get('[data-field=scope] input').setValue('profile')
  await submit()
  expect(view.get('[data-field=scope] [role=alert]').text()).toContain('openid')
  expect(body()).toBeUndefined()
  await view.get('[data-field=scope] input').setValue('openid profile')
  await submit()
  expect(JSON.parse(body().configJson)).toEqual(JSON.parse(saved.configJson))
  await clickAction(view,t('common.edit'))
  await view.get('[data-field=jwks] textarea').setValue(JSON.stringify(publicKeys))
  expect(view.find('[data-field=metadataAddress]').exists()).toBe(false)
  await submit()
  expect(view.find('[data-field=authorizeUrl] [role=alert]').exists()).toBe(true)
  await view.get('[data-field=authorizeUrl] input').setValue(issuer+'/authorize')
  await view.get('[data-field=tokenUrl] input').setValue(issuer+'/token')
  await submit()
  expect(JSON.parse(body().configJson)).toEqual({...oidc, authorizeUrl:issuer+'/authorize',tokenUrl:issuer+'/token',jwks:publicKeys})
  expect(body().secret).toBe('')
})
it('OIDC 拒绝不安全地址、缺失 openid、空集、私钥和双重编码，保留 4000 字符限制',()=>{
  for(const url of ['http://login.example.com','https://127.0.0.1','https://local','https://user@login.example.org','https://a.example.org/?query=1']) {
    expect(oidcConfig({...oidc,issuer:url})).toEqual({invalid:'issuer'})
  }
  for(const keys of [[],{keys:[]},{keys:[{kty:'oct'}]},{keys:[{...publicKeys.keys[0],d:'private'}]},JSON.stringify(publicKeys)]) {
    expect(parseKeySet(JSON.stringify(keys))).toBeUndefined()
  }
  expect(oidcConfig({...oidc,scope:'notopenid'})).toEqual({invalid:'scope'})
  expect(oidcConfig({...oidc,clientId:'a'.repeat(4000)})).toMatchObject({tooLong:true})
  expect(oidcConfig({...oidc,tokenUrl:'',metadataAddress:' ',secret:'not-in-config'})).toEqual({configJson:JSON.stringify(oidc)})
})
it('uses only explicit active dictionary defaults for the provider and LDAP choices',async()=>{
  const dicts = useSessionStore().dicts
  dicts.common_status[1].isDefault = true
  Object.assign(dicts.yes_no[0], {isDefault:true,status:2})
  api.mockResolvedValue([])
  const view=mount(Providers,{global})
  await flushPromises()
  await view.get('.heading-actions button').trigger('click')
  const type = view.get('.modal').getComponent({name:'AdaptiveSelect'})
  type.vm.$emit('update:modelValue','LDAP')
  type.vm.$emit('change','LDAP')
  await flushPromises()
  expect(view.get('[data-field=enabled] .t-is-checked').text()).toBe('Disabled')
  expect(view.find('[data-field=useSsl] .t-is-checked').exists()).toBe(false)
  dicts.yes_no[1].isDefault = true
  type.vm.$emit('change','OIDC')
  type.vm.$emit('change','LDAP')
  await flushPromises()
  expect(view.get('[data-field=useSsl] .t-is-checked').text()).toBe('No')
})
it('binds an enabled LDAP identity using the signed-in account',async()=>{
  api.mockImplementation(async url=>url==='/auth/providers'?{providers:[row]}:[])
  const view=mount(Bindings,{global:{plugins:global.plugins},props:{tenantCode:'demo',disabled:false}})
  await flushPromises()
  await view.get('.binding button').trigger('click')
  const form = new DOMWrapper(document.body.querySelector<HTMLFormElement>('.t-dialog.page-dialog #ldap-binding')!)
  expect(view.find('form').exists()).toBe(false)
  await form.get('input').setValue('test')
  await form.get('input[type=password]').setValue('example')
  await form.trigger('submit')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/account/bindings/ldap',{method:'POST',body:{providerId:'2',tenantCode:'demo',account:'test',password:'example'}})
  expect(document.getElementById('ldap-binding')).toBeNull()
})
it('limits view-only access to provider details',async()=>{
  useSessionStore().current!.permissions=['settings.view']
  api.mockResolvedValue([row])
  const view=mount(Providers,{global})
  await flushPromises()
  expect(view.findAll('.table-action')).toHaveLength(1)
  await view.get('.table-action').trigger('click')
  expect(view.find('input[type=password]:disabled').exists()).toBe(true)
  expect(view.find('button[type=submit]').exists()).toBe(false)
})
it('rejects a mismatched state before requesting and retains the original session on binding',async()=>{
  const router=createRouter({history:createMemoryHistory(),routes:['/account','/oauth/callback'].map(path=>({path,component:Callback}))})
  await router.push('/oauth/callback?state=ok&code=c')
  const session=useSessionStore()
  const user=session.current
  for(const state of ['invalid','ok']){
    await router.push('/oauth/callback?state=ok&code=c')
    sessionStorage.setItem('luxiu.oauth',JSON.stringify({providerId:'2',bind:true,state}))
    api.mockResolvedValue({bound:true})
    const view=mount(Callback,{global:{plugins:[router]}})
    await flushPromises()
    expect(sessionStorage.getItem('luxiu.oauth')).toBeNull()
    if(state==='invalid') expect(api).not.toHaveBeenCalled()
    else {
      expect(api).toHaveBeenCalledWith('/auth/oauth/2/callback',expect.objectContaining({body:{state:'ok',code:'c'}}))
      expect(session.current).toBe(user)
      expect(router.currentRoute.value.path).toBe('/account')
    }
    view.unmount()
  }
})
it('lists external identities, confirms unlink and requests binding with the session',async()=>{
  api.mockImplementation(async url=>url==='/account/bindings'?[{id:'1',providerId:'2',providerType:'OIDC',externalName:'Linked'}]:
    url==='/auth/providers'?{providers:[{id:'3',providerType:'FEISHU',name:'Feishu'}]}:{})
  const view=mount(Bindings,{props:{tenantCode:'demo',disabled:false}})
  await flushPromises()
  expect(view.text()).toContain('Linked')
  await view.findAll('button')[0].trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/account/bindings/1',{method:'DELETE'})
  await view.findAll('button')[1].trigger('click')
  await flushPromises()
  expect(api).toHaveBeenCalledWith('/auth/oauth/3/authorize',expect.objectContaining({anonymous:false,body:{bind:true,tenantCode:'demo'}}))
})
