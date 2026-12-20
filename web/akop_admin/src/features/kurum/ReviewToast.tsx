import './ReviewPage.css'

/** İnceleme işleminin sonucu; sayfanın neresinde olunursa olunsun görünür. */
export default function ReviewToast({ message, onUndo, onClose }: { message: string; onUndo?: () => void; onClose: () => void }) {
  return (
    <div className="review-toast" role="status">
      <p>{message}</p>
      {onUndo && <button type="button" onClick={onUndo}>Geri al</button>}
      <button type="button" aria-label="Bildirimi kapat" onClick={onClose}>×</button>
    </div>
  )
}
