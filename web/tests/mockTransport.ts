/** Record both configuration URLs and openapi-fetch Request objects in HTTP assertions. */
export function mockTransport(handle: (url: string, init: RequestInit) => Promise<Response>) {
  return async (input: string | Request, init?: RequestInit) => {
    if (typeof input === 'string') return handle(input, init ?? {})
    const url = new URL(input.url)
    return handle(url.origin === location.origin ? url.pathname + url.search : url.href, {
      method: input.method, headers: input.headers, credentials: input.credentials,
      signal: input.signal, cache: input.cache, keepalive: input.keepalive,
      body: input.body ? await input.text() : undefined,
    })
  }
}
