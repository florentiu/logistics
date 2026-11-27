import { IconChevronLeft, IconChevronRight } from '@tabler/icons-react'
import { useRef } from 'react'
import styles from './list.module.css'

/**
 * Ziua unui formular de filtre (yyyy-MM-dd), cu săgețile spre ziua dinainte și de după, care și caută
 * (trimit formularul).
 */
export function DateField({ id, name, value }: { id: string; name: string; value: string }) {
  const input = useRef<HTMLInputElement>(null)

  function step(days: number) {
    const field = input.current
    if (!field?.value) return
    const [year, month, date] = field.value.split('-').map(Number)
    field.value = new Date(Date.UTC(year, month - 1, date + days)).toISOString().slice(0, 10)
    field.form?.requestSubmit()
  }

  return (
    <div className={styles.dateField}>
      <button type="button" className={styles.step} aria-label="Ziua dinainte" onClick={() => step(-1)}>
        <IconChevronLeft size={16} aria-hidden="true" />
      </button>
      <input ref={input} type="date" id={id} name={name} defaultValue={value} />
      <button type="button" className={styles.step} aria-label="Ziua de după" onClick={() => step(1)}>
        <IconChevronRight size={16} aria-hidden="true" />
      </button>
    </div>
  )
}
