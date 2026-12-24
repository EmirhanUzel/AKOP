import { cleanup } from '@testing-library/react'
import { afterEach, vi } from 'vitest'
import { queryClient } from '../core/api/useLive'

// jsdom'da yok; testte her öğe görünür sayılır
class VisibleObserver {
  private notify: (entries: { isIntersecting: boolean }[]) => void
  constructor(notify: VisibleObserver['notify']) {
    this.notify = notify
  }
  observe() {
    this.notify([{ isIntersecting: true }])
  }
  disconnect() {}
}
// jsdom'da yok; testte öğelerin boyu değişmez
class IdleResizeObserver {
  observe() {}
  disconnect() {}
}
Object.assign(globalThis, { IntersectionObserver: VisibleObserver, ResizeObserver: IdleResizeObserver })

afterEach(() => {
  cleanup()
  sessionStorage.clear()
  queryClient.clear()
  window.history.replaceState({}, '', '/')
  vi.unstubAllGlobals()
})
