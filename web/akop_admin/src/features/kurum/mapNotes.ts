export type MapNote = { id: string; latitude: number; longitude: number; text: string }

export const NOTE_MAX = 300

const key = (owner: string) => `akop_map_notes:${owner}`

/**
 * Kurumun haritaya aldığı notlar.
 * shortcut: yalnızca bu tarayıcıda saklanır; backend'de not ucu açılınca oraya taşınmalı, yoksa ekip arkadaşları görmez
 */
export function loadNotes(owner: string): MapNote[] {
  try {
    const saved: unknown = JSON.parse(localStorage.getItem(key(owner)) ?? '[]')
    return Array.isArray(saved) ? saved : []
  } catch {
    return []
  }
}

/** Kaydedilemezse (depolama dolu ya da kapalı) false döner. */
export function saveNotes(owner: string, notes: MapNote[]): boolean {
  try {
    localStorage.setItem(key(owner), JSON.stringify(notes))
    return true
  } catch {
    return false
  }
}
