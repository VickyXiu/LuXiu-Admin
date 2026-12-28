export const fieldKinds = {
  text: 'devtools.formBuilder.text',
  textarea: 'devtools.formBuilder.textarea',
  integer: 'devtools.formBuilder.integer',
  select: 'devtools.formBuilder.select',
  user: 'devtools.formBuilder.user',
  switch: 'devtools.formBuilder.switch',
  date: 'devtools.formBuilder.date',
} as const

export type FieldKind = keyof typeof fieldKinds
