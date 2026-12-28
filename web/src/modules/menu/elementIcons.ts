import * as icons from '@element-plus/icons-vue'

export const elementNames = Object.keys(icons)
export function elementIcon(name: string) {
  return Object.hasOwn(icons, name) ? icons[name as keyof typeof icons] : icons.Document
}
