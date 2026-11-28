import type { CarrierDocument, CarrierOptionsDocument, Company, SettingsDocument } from '../api/generated.ts'

// Ce ține formularul Setări și cum se leagă câmpurile lui de erorile API-ului. Numele unui câmp e cheia erorii
// lui în răspuns („company.name”, „carriers[0].perParcel”, „smallByZone[banat]”); din el vin id-ul controlului
// (f-…) și al mesajului (err-…).

/** Un transportator în formular: cu opțiunile Innoship (gata de completat) și cheia API (goală: neschimbată). */
export type DraftCarrier = Required<Omit<CarrierDocument, 'options' | 'apiKey'>> & { options: CarrierOptionsDocument; apiKey: string }

/** Documentul din formular, cu toate câmpurile. */
export type Draft = Required<Omit<SettingsDocument, 'carriers' | 'company'>> & { carriers: DraftCarrier[]; company: Required<Company> }

/** Erorile pe câmpuri: nume → mesaj. */
export type FieldErrors = Record<string, string>

export const blankOptions: CarrierOptionsDocument = { location: '', courierId: null, serviceId: 1 }

/**
 * Formularul din setările primite. Contractul are câmpurile documentului opționale, pentru că la salvare ce
 * lipsește ia valoarea implicită; răspunsul API-ului le are însă pe toate.
 */
export function draftOf(settings: SettingsDocument): Draft {
  return { ...settings, carriers: settings.carriers!.map((carrier) => ({ ...carrier, options: carrier.options ?? blankOptions, apiKey: '' })) } as Draft
}

/** Atributele controlului unui câmp: id-ul și, cu eroare, marcajul ei și legătura cu mesajul. */
export function control(name: string, errors: FieldErrors, className = 'form-control') {
  const error = errors[name]
  return {
    id: `f-${name}`,
    className: error ? `${className} is-invalid` : className,
    'aria-invalid': error ? true : undefined,
    'aria-describedby': error ? `err-${name}` : undefined,
  }
}

/** Un câmp numeric gol pleacă null: API-ul îl refuză pe câmp, nu-l salvează ca 0. */
export const amount = (value: string) => (value.trim() === '' ? null : Number(value))
