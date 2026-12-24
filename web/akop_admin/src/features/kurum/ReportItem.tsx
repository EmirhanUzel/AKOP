import type { ReactNode } from 'react'
import AuthPhoto from './AuthPhoto'
import { relativeTime, type PoolReport } from './pool'
import { PriorityBadge } from './ReportDetail'

const PHOTO_ICON = (
  <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.6" strokeLinejoin="round" aria-hidden="true">
    <rect x="3" y="5" width="18" height="14" rx="2" />
    <path d="m3 16 5-5 5 5 3-3 5 5" />
  </svg>
)

type Props = { report: PoolReport; token: string; selected: boolean; onOpen: () => void; children?: ReactNode }

/** Havuz ve inceleme listesindeki ihbar kartı; [children] ekrana özel rozetlerdir. */
export default function ReportItem({ report: r, token, selected, onOpen, children }: Props) {
  return (
    <li>
      <button type="button" className="pool-item" aria-current={selected ? 'true' : undefined} onClick={onOpen}>
        <span className="pool-thumb">
          {r.imageUrls.length > 0 ? (
            <AuthPhoto key={r.imageUrls[0]} path={r.imageUrls[0]} token={token} alt="" placeholder={PHOTO_ICON} />
          ) : (
            <span className="pool-photo-empty">{PHOTO_ICON}</span>
          )}
        </span>
        <span className="pool-item-body">
          <span className="pool-item-title">{r.title}</span>
          <span className="pool-item-meta">
            {r.categoryName} · {r.district ?? r.city} · {relativeTime(r.createdAt)}
          </span>
          <span className="pool-item-badges">
            <PriorityBadge report={r} />
            {children}
          </span>
        </span>
      </button>
    </li>
  )
}
