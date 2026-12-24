import { focusManager, QueryClient, useQuery } from '@tanstack/react-query'
import { useEffect } from 'react'
import { ApiError } from './http'

const REFRESH_MS = 30_000

// networkMode: internet yokken de yerel servislere istek atılabilsin
export const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false, networkMode: 'always' } } })

// Varsayılan yalnızca sekme değişimini dinler; yan yana duran pencereler arasında geçiş de sayılır
focusManager.setEventListener((onFocus) => {
  const listener = () => onFocus()
  window.addEventListener('focus', listener)
  document.addEventListener('visibilitychange', listener)
  return () => {
    window.removeEventListener('focus', listener)
    document.removeEventListener('visibilitychange', listener)
  }
})
// QueryClientProvider kullanılmıyor; pencere dinleyicisini istemciye bağlayan çağrı bu
queryClient.mount()

/**
 * Sunucu verisini güncel tutar: 30 saniyede bir ve pencereye dönünce yeniden çeker, hatadan sonra da denemeyi sürdürür.
 * Yenileme başarısızsa eldeki veri kalır. 401'de (oturum yenilenemedi) [onSignOut] çağrılır.
 */
export function useLive<T>(queryKey: string[], load: () => Promise<T>, onSignOut?: () => void) {
  const { data, error, refetch } = useQuery({ queryKey, queryFn: load, refetchInterval: REFRESH_MS }, queryClient)

  useEffect(() => {
    if (error instanceof ApiError && error.status === 401) onSignOut?.()
  }, [error, onSignOut])

  /** Yapılan işlemin sonucunu listeye yazar; süren yenileme eski veriyle üstüne yazmasın diye önce iptal edilir. */
  async function setData(change: (current: T) => T) {
    await queryClient.cancelQueries({ queryKey })
    queryClient.setQueryData<T>(queryKey, (current) => (current === undefined ? current : change(current)))
  }

  return { data, error, refetch, setData }
}
