import { IconAlertTriangle } from '@tabler/icons-react'
import { useCallback, useEffect, useRef, useState } from 'react'
import { getApiAttention, type AttentionCounts, type AttentionResponse } from '../api/generated.ts'
import { AddressLink } from './address-link.tsx'
import styles from './attention.module.css'

const REFRESH_MS = 60_000

async function load(): Promise<AttentionResponse> {
  const response = await getApiAttention()
  if (response.status !== 200) throw new Error('GET /api/attention: răspuns neașteptat')
  return response.data
}

/** „1 critic · 2 de azi · 3 de urmărit”, pentru capul listei. */
function summary(counts: AttentionCounts) {
  return [
    counts.critical ? `${counts.critical} ${counts.critical === 1 ? 'critic' : 'critice'}` : '',
    counts.warning ? `${counts.warning} de azi` : '',
    counts.info ? `${counts.info} de urmărit` : '',
  ]
    .filter(Boolean)
    .join(' · ')
}

/** Ce spune butonul cititorului de ecran: câte sunt urgente, dintre care câte critice. */
function label(counts: AttentionCounts | undefined) {
  if (!counts) return 'De rezolvat'
  const urgent = counts.critical + counts.warning
  if (urgent === 0) return 'De rezolvat: nimic urgent'
  return `De rezolvat: ${urgent}` + (counts.critical ? `, dintre care ${counts.critical} ${counts.critical === 1 ? 'critic' : 'critice'}` : '')
}

/**
 * „De rezolvat”, din bara de sus: triunghiul cu numărul celor critice și al celor de azi și lista lor,
 * fiecare spre pagina unde se rezolvă. Lista se citește din nou la un minut (cu fereastra vizibilă), la
 * fiecare pagină nouă și când se deschide.
 */
export function Attention({ pathname, buttonClassName }: { pathname: string; buttonClassName: string }) {
  const [attention, setAttention] = useState<AttentionResponse | null>(null)
  const menu = useRef<HTMLDivElement>(null)

  // lista se pune în stare când vine răspunsul
  const refresh = useCallback(() => {
    load().then(setAttention, (error: unknown) => console.error(error))
  }, [])

  useEffect(() => {
    const timer = window.setInterval(() => document.visibilityState === 'visible' && refresh(), REFRESH_MS)
    return () => window.clearInterval(timer)
  }, [refresh])

  // la fiecare pagină: lista din nou, iar meniul se închide
  useEffect(() => {
    refresh()
    if (menu.current?.matches(':popover-open')) menu.current.hidePopover()
  }, [pathname, refresh])

  const counts = attention?.counts
  const urgent = counts ? counts.critical + counts.warning : 0

  return (
    <>
      <button
        type="button"
        popoverTarget="attention"
        className={`${buttonClassName} ${styles.button}`}
        aria-label={label(counts)}
        title="De rezolvat"
        onClick={refresh}
      >
        <IconAlertTriangle size={18} aria-hidden="true" />
        {urgent > 0 && <span className={counts?.critical ? `${styles.count} ${styles.critical}` : styles.count}>{urgent}</span>}
      </button>
      <div id="attention" popover="auto" ref={menu} className={styles.menu}>
        <div className={styles.head}>
          <strong>De rezolvat</strong>
          <span>{counts ? summary(counts) : ''}</span>
        </div>
        <div className={styles.list}>
          {!attention && <p className={styles.empty}>Se încarcă…</p>}
          {attention?.items.length === 0 && <p className={`${styles.empty} ${styles.clear}`}>Nimic de rezolvat acum.</p>}
          {attention?.items.map((item) => (
            <AddressLink key={item.key} href={`/${item.url}`} className={`${styles.item} ${styles[item.severity] ?? ''}`}>
              <span className={styles.severity}>{item.severityTitle}</span>
              <span className={styles.text}>
                <strong>{item.title}</strong>
                <span>{item.detail}</span>
              </span>
            </AddressLink>
          ))}
        </div>
      </div>
    </>
  )
}
