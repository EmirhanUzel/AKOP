import { useEffect, useState } from 'react'
import { REPORT_API, requestBlob } from '../../core/api/http'

/** İhbar fotoğrafı. [path] sunucunun göreli adresidir (/api/Reports/pool/…/images/…). */
export default function AuthPhoto({ path, token, alt }: { path: string; token: string; alt: string }) {
  const [src, setSrc] = useState('')
  const [failed, setFailed] = useState(false)

  useEffect(() => {
    let active = true
    let objectUrl = ''
    requestBlob(path.replace(/^\/api/, REPORT_API), token)
      .then((blob) => {
        if (!active) return
        objectUrl = URL.createObjectURL(blob)
        setSrc(objectUrl)
      })
      .catch(() => active && setFailed(true))
    return () => {
      active = false
      if (objectUrl) URL.revokeObjectURL(objectUrl)
    }
  }, [path, token])

  if (!src) return <span className="pool-photo-empty">{failed ? 'Fotoğraf yüklenemedi' : 'Yükleniyor…'}</span>
  return <img src={src} alt={alt} />
}
