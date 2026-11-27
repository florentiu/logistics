import { Dropdown } from 'bootstrap'
import { useEffect, useRef } from 'react'
import { useGetApiAttention, type AttentionCounts } from '../api/generated.ts'
import { AttentionRows, AttentionSummary } from './attention-list.tsx'
import { Icon } from '../ui/icon.tsx'

const REFRESH_MS = 60_000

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
export function Attention({ pathname }: { pathname: string }) {
  const { data: attention, refetch } = useGetApiAttention({ query: { refetchInterval: REFRESH_MS } })
  const button = useRef<HTMLButtonElement>(null)

  // la fiecare pagină, meniul se închide
  useEffect(() => {
    if (button.current) Dropdown.getInstance(button.current)?.hide()
  }, [pathname])

  const counts = attention?.counts
  const urgent = counts ? counts.critical + counts.warning : 0

  return (
    <div className="dropdown">
      <button
        type="button"
        ref={button}
        data-bs-toggle="dropdown"
        aria-expanded="false"
        className="shell-btn shell-attention"
        aria-label={label(counts)}
        title="De rezolvat"
        onClick={() => void refetch()}
      >
        <Icon name="alert-triangle" />
        {urgent > 0 && <span className={counts?.critical ? 'attention-count is-critical' : 'attention-count'}>{urgent}</span>}
      </button>
      <div className="dropdown-menu dropdown-menu-end attention-menu">
        <div className="attention-menu-head">
          <strong>De rezolvat</strong>
          <span>{counts && <AttentionSummary counts={counts} />}</span>
        </div>
        <div className="attention-list">
          {!attention && <p className="attention-empty">Se încarcă…</p>}
          {attention && <AttentionRows items={attention.items} menu />}
        </div>
      </div>
    </div>
  )
}
