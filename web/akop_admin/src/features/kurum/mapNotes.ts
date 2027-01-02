import { INSTITUTION_API, request } from '../../core/api/http'

/** Kurumun haritaya aldığı ortak not; kurumdaki herkes görür ve düzenler. */
export type MapNote = { id: string; latitude: number; longitude: number; text: string }

export const NOTE_MAX = 300

const NOTES = `${INSTITUTION_API}/MapNotes`

export const fetchNotes = (token: string) => request<MapNote[]>(NOTES, {}, token)

/** [note.id] boşsa yeni not açar. */
export function saveNote(token: string, { id, latitude, longitude, text }: MapNote): Promise<MapNote> {
  return request<MapNote>(id ? `${NOTES}/${id}` : NOTES, { method: id ? 'PUT' : 'POST', body: JSON.stringify({ latitude, longitude, text }) }, token)
}

export const deleteNote = (token: string, id: string) => request<void>(`${NOTES}/${id}`, { method: 'DELETE' }, token)
