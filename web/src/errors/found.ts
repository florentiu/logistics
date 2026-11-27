import { notFound } from '@tanstack/react-router'
import { ApiError } from '../api/http.ts'

/**
 * Ce încarcă ruta unui lucru după id (o sosire, un inventar): „pagina nu există” când id-ul nu e un număr
 * de la 1 în sus sau când serverul spune că nu există (404).
 */
export async function found<T>(id: number, load: () => Promise<T>): Promise<T> {
  if (!Number.isInteger(id) || id < 1) throw notFound()
  try {
    return await load()
  } catch (error) {
    if (error instanceof ApiError && error.status === 404) throw notFound()
    throw error
  }
}
