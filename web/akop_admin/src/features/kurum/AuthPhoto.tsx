import { useEffect, useRef, useState, type ReactNode } from 'react'
import { REPORT_API, requestBlob } from '../../core/api/http'

type Props = {
  /** Sunucunun göreli adresi (/api/Reports/pool/…/images/…). */
  path: string
  token: string
  alt: string
  /** Yüklenirken ya da yüklenemezse yazı yerine gösterilir. */
  placeholder?: ReactNode
}

/**
 * İhbar fotoğrafı; ekrana girince istenir.
 * shortcut: listede de tam boy fotoğraf iner; uzun listeler yavaşlarsa sunucuya küçük resim ucu gerekir
 */
export default function AuthPhoto({ path, token, alt, placeholder }: Props) {
  const ref = useRef<HTMLSpanElement>(null)
  const [visible, setVisible] = useState(false)
  const [src, setSrc] = useState('')
  const [failed, setFailed] = useState(false)

  useEffect(() => {
    const observer = new IntersectionObserver((entries) => {
      if (entries.some((e) => e.isIntersecting)) setVisible(true)
    })
    observer.observe(ref.current!)
    return () => observer.disconnect()
  }, [])

  useEffect(() => {
    if (!visible) return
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
  }, [path, token, visible])

  if (!src) return <span ref={ref} className="pool-photo-empty">{placeholder ?? (failed ? 'Fotoğraf yüklenemedi' : 'Yükleniyor…')}</span>
  return <img src={src} alt={alt} />
}
