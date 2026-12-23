/** Yükleme hatası; servis düzelince sayfa yenilenmeden yeniden denenir. */
export default function LoadError({ message, onRetry }: { message: string; onRetry: () => void }) {
  return (
    <div className="org-form-error org-load-error">
      <span role="alert">{message}</span>
      <button type="button" className="org-secondary" onClick={() => onRetry()}>Tekrar dene</button>
    </div>
  )
}
