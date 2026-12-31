import NProgress from 'nprogress'
import 'nprogress/nprogress.css'
import type { Router, RouteLocationNormalized } from 'vue-router'
import './progress.css'

export function installRouteProgress(router: Router) {
  NProgress.configure({ showSpinner: false })
  // 交叠导航中，旧请求晚到的取消通知不能提前结束新路由的进度。
  let pending: RouteLocationNormalized | undefined
  router.beforeEach(to => {
    pending = to
    if (!NProgress.isStarted()) NProgress.start()
  })
  function finish(to: RouteLocationNormalized) {
    if (!pending || (pending !== to && pending !== to.redirectedFrom)) return
    pending = undefined
    NProgress.done()
  }
  router.afterEach(finish)
  router.onError((_, to) => finish(to))
}
