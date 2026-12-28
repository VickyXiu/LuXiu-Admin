import { QueryClient } from '@tanstack/vue-query'
import { ref } from 'vue'

export const queryClient = new QueryClient({
  defaultOptions: {
    queries: { retry: false, refetchOnWindowFocus: false, networkMode: 'always' },
  },
})

// A session change must also detach active observers from their previous placeholder data.
export const queryScope = ref(0)
export function resetQueries() {
  queryClient.clear()
  queryScope.value++
}
