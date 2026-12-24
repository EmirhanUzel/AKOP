import { cleanup } from '@testing-library/react'
import { afterEach, vi } from 'vitest'
import { queryClient } from '../core/api/useLive'

afterEach(() => {
  cleanup()
  sessionStorage.clear()
  queryClient.clear()
  window.history.replaceState({}, '', '/')
  vi.unstubAllGlobals()
})
