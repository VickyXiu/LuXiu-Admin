// 编辑中的行可重名、为空或被重排。用对象身份关联过渡节点，不把界面键写入业务数据。
const keys = new WeakMap<object, number>()
let sequence = 0

export function editorRowKey(row: object) {
  let key = keys.get(row)
  if (key === undefined) {
    key = ++sequence
    keys.set(row, key)
  }
  return key
}
