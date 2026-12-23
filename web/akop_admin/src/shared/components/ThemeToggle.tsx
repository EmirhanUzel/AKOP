import { useState } from 'react'

/** Açık/karanlık mod düğmesi. Kayıtlı tercih sayfa açılırken index.html'de uygulanır; tercih yoksa açık mod. */
export default function ThemeToggle() {
  const [dark, setDark] = useState(document.documentElement.dataset.theme === 'dark')

  function toggle() {
    const theme = dark ? 'light' : 'dark'
    const apply = () => {
      document.documentElement.dataset.theme = theme
      setDark(!dark)
    }
    // Desteklemeyen tarayıcıda geçiş efektsiz olur
    if ('startViewTransition' in document) document.startViewTransition(apply)
    else apply()
    try {
      localStorage.setItem('akop_theme', theme)
    } catch {
      // depolama kapalıysa tercih sayfa yenilenince unutulur
    }
  }

  return (
    <button type="button" className="admin-theme" onClick={toggle}>
      <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
        <path
          d={
            dark
              ? 'M12 8a4 4 0 1 0 0 8 4 4 0 0 0 0-8ZM12 2v2M12 20v2M2 12h2M20 12h2M4.9 4.9l1.4 1.4M17.7 17.7l1.4 1.4M4.9 19.1l1.4-1.4M17.7 6.3l1.4-1.4'
              : 'M20 14.5A8 8 0 0 1 9.5 4a8 8 0 1 0 10.5 10.5Z'
          }
        />
      </svg>
      <span>{dark ? 'Açık mod' : 'Karanlık mod'}</span>
    </button>
  )
}
