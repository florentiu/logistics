import { IconAlertTriangle } from '@tabler/icons-react'
import { useEffect, useRef } from 'react'
import { useGetApiAttention, type AttentionCounts } from '../api/generated.ts'
import { AddressLink } from './address-link.tsx'
import styles from './attention.module.css'

const REFRESH_MS = 60_000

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
 * fiecare spre pagina unde se rezolvă. Lista se citește din nou la un minut (cu fereastra vizibilă),
 * când revii în fereastră și când se deschide.
 */
export function Attention({ pathname, buttonClassName }: { pathname: string; buttonClassName: string }) {
  const { data: attention, refetch } = useGetApiAttention({ query: { refetchInterval: REFRESH_MS } })
  const menu = useRef<HTMLDivElement>(null)

  // la fiecare pagină, meniul se închide
  useEffect(() => {
    if (menu.current?.matches(':popover-open')) menu.current.hidePopover()
  }, [pathname])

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
        onClick={() => void refetch()}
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
