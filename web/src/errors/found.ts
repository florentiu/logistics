import { notFound } from '@tanstack/react-router'
import { ApiError } from '../api/http.ts'

/** Ce încarcă ruta unui lucru: „pagina nu există” când serverul spune că nu există (404). */
export async function existing<T>(load: () => Promise<T>): Promise<T> {
  try {
    return await load()
  } catch (error) {
    if (error instanceof ApiError && error.status === 404) throw notFound()
    throw error
  }
}

/** Ce încarcă ruta unui lucru după id (o sosire, un inventar): „pagina nu există” și când id-ul nu e un număr de la 1 în sus. */
export async function found<T>(id: number, load: () => Promise<T>): Promise<T> {
  if (!Number.isInteger(id) || id < 1) throw notFound()
  return existing(load)
}
