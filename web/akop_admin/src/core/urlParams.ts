import { useSyncExternalStore } from 'react'

function subscribe(onChange: () => void) {
  window.addEventListener('popstate', onChange)
  return () => window.removeEventListener('popstate', onChange)
}

function go(method: 'pushState' | 'replaceState', params: URLSearchParams) {
  const search = params.toString()
  window.history[method](null, '', window.location.pathname + (search && `?${search}`))
  // pushState/replaceState olay üretmez; dinleyen bileşenlere haber verilir
  window.dispatchEvent(new PopStateEvent('popstate'))
}

/** Adresteki değer (?ad=…), yoksa boş metin. Sayfa yenilenince ekran aynı yerde açılır. */
export function useUrlParam(name: string): string {
  return useSyncExternalStore(subscribe, () => new URLSearchParams(window.location.search).get(name) ?? '')
}

/** Verilenleri değiştirir, ötekiler kalır; boş değer adresten silinir. */
export function setUrlParam(name: string, value: string) {
  const params = new URLSearchParams(window.location.search)
  if (value) params.set(name, value)
  else params.delete(name)
  go('replaceState', params)
}

/** Sekmeye verilen süzgeçlerle geçer; önceki sekmeninkiler silinir, tarayıcının Geri düğmesi önceki sekmeyi açar. */
export const openTab = (tab: string, filters?: Record<string, string>) => go('pushState', new URLSearchParams({ sekme: tab, ...filters }))

export const clearUrlParams = () => go('replaceState', new URLSearchParams())
