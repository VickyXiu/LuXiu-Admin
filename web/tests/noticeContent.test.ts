/** 测试 --> 员工阅读页面继续展示已经停用的存量字典项。 */
import { mount } from '@vue/test-utils'
import { expect, it } from 'vitest'
import NoticeContent from '../src/modules/collaboration/components/NoticeContent.vue'

/** 公告内容组件接收到已停用的历史选项时，仍展示当条公告选用的标签。 */
it('显示公告保留的字典标签和停用状态', () => {
  const view = mount(NoticeContent, {
    props: { content: '通知正文', format: 'PLAIN', priority: { label: '紧急', enabled: false } },
  })
  expect(view.text()).toContain('优先级')
  expect(view.text()).toContain('紧急')
  expect(view.text()).toContain('已停用')
  view.unmount()
})
