import { useState } from 'react'
import { decisionError } from './pool'

/** Düğmeye bağlı tek istek: sürerken [busy], hata olursa [error] dolar. */
export function useAction() {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')

  async function run(action: () => Promise<void>) {
    setBusy(true)
    setError('')
    try {
      await action()
    } catch (err) {
      setError(decisionError(err))
    } finally {
      setBusy(false)
    }
  }

  return { busy, error, run }
}
