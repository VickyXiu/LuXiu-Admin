import { describe, it, expect } from 'vitest'
import { displayField, approvalFields, prepareForm, copyForStart, type ApprovalForm } from '../src/modules/oa/model/formModel'

const schema: ApprovalForm = {
  fields: [
    { key:'cost', kind:'integer', label:'Cost', min:0, max:500, required:true },
    { key:'meal', kind:'switch', label:'Meal', required:true },
    { key:'subject', kind:'textarea', label:'Subject', required:true },
    { key:'secret', kind:'text', label:'Confidential' },
    { key:'reference', kind:'text', label:'Reference' },
    { key:'unspecified', kind:'text', label:'No access' },
    { key:'choice', kind:'select', label:'Choice', options:[{label:'Blue',value:1},{label:'Red',value:2,disabled:true}] },
    { key:'date', kind:'date', label:'Date' },
  ],
  fieldPermissions:{cost:'EDIT', meal:'EDIT', subject:'EDIT', secret:'HIDDEN', reference:'READONLY', choice:'EDIT', date:'EDIT'},
  selections:[{nodeKey:'finance',type:'APPROVAL',name:'Finance'}],
}
const data={ cost:0, meal:false, subject:'Travel', secret:'private', reference:'immutable', unspecified:'unknown' }
const selected={finance:['999999999999999999'], hidden:['1']}
describe('OA form projections',()=>{
  it('starts blank, renders only permitted fields and submits only explicit editable values and requested selections',()=>{
    expect(approvalFields(schema).map(f=>f.key)).toEqual(['cost','meal','subject','reference','choice','date'])
    expect(copyForStart(schema,{})).toEqual({})
    expect(prepareForm(schema,{},{}).errors).toMatchObject({cost:expect.any(String),meal:expect.any(String),subject:expect.any(String)})
    expect(prepareForm(schema,data,selected)).toMatchObject({
      data:{cost:0,meal:false,subject:'Travel'}, selections:{finance:selected.finance}, errors:{}, selectionErrors:{},
    })
    expect(prepareForm(schema,data,selected).data).toEqual({cost:0,meal:false,subject:'Travel'})
    expect(prepareForm(schema,data,selected).selections).toEqual({finance:selected.finance})
    expect(prepareForm(schema,{...data,choice:undefined},selected).data.choice).toBeNull()
  })
  it('requires real selections, checks the frozen schema and drops removed options when starting again',()=>{
    for (const finance of [[],['2','2'],['0'],['1','-2']]) {
      expect(prepareForm(schema,data,{finance}).selectionErrors.finance).toBeTruthy()
    }
    const changes={...data,subject:'  ',cost:-1,choice:2,date:'2026-02-29',meal:null}
    const errors=prepareForm(schema,changes,{}).errors
    expect(Object.keys(errors).sort()).toEqual(['choice','cost','date','meal','subject'])
    expect(copyForStart(schema,{...data,choice:2,date:'2028-02-29'})).toEqual({cost:0,meal:false,subject:'Travel',date:'2028-02-29'})
    expect(prepareForm({...schema,fieldPermissions:{}},data,selected).data).toEqual({})
  })
})

it('does not render unknown values from expired field options in the read-only document',()=>{
  const field={key:'kind',label:'Category',kind:'select' as const,editable:false,options:[{value:'A',label:'Travel'}]}
  expect(displayField(field,['A','UNKNOWN_CATEGORY','885239092219973'])).toBe('Travel / — / —')
  expect(displayField({...field,kind:'user'},'885239092219973')).toBe('—')
})
