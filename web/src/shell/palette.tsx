import { useRouter } from '@tanstack/react-router'
import { IconSearch, type Icon } from '@tabler/icons-react'
import { useCallback, useEffect, useRef, useState, type KeyboardEvent, type MouseEvent } from 'react'
import { getApiSearch } from '../api/generated.ts'
import { home, pathOf, sections, shortcutOf } from './menu.ts'
import { openAddress } from './open.ts'
import styles from './palette.module.css'

const MIN_LENGTH = 2 // ca AppSearch.MinLength
const DEBOUNCE_MS = 150 // cât se așteaptă după ultima tastă, înainte de căutarea pe server

/** Un rezultat: o pagină (cu iconița și scurtătura ei) sau ce a găsit serverul (un cod). */
type Option = { title: string; detail: string; hint: string; kbd: string; icon?: Icon; code: boolean; href: string }
type Group = { title: string; items: Option[] }

// ca AppSearch.Normalize: litere mici, fără diacritice, fără spații și cratime
const normalize = (text: string) =>
  text
    .normalize('NFD')
    .replace(/[̀-ͯ]/g, '')
    .toLowerCase()
    .replace(/[\s-]+/g, '')

const pages: Option[] = [
  { title: home.label, detail: '', hint: '', kbd: shortcutOf(home), icon: home.icon, code: false, href: pathOf(home) },
  ...sections.flatMap((section) =>
    section.pages.map((page) => ({
      title: page.label,
      detail: section.title,
      hint: '',
      kbd: shortcutOf(page),
      icon: page.icon,
      code: false,
      href: pathOf(page),
    })),
  ),
]

/** Paginile potrivite: întâi cele al căror nume începe cu textul căutat. */
function matchPages(query: string): Option[] {
  if (query === '') return pages
  const needle = normalize(query)
  const found = pages.filter((page) => normalize(page.title + page.detail).includes(needle))
  const starts = (page: Option) => normalize(page.title).startsWith(needle)
  return [...found.filter(starts), ...found.filter((page) => !starts(page))]
}

/** Grupurile: paginile, apoi ce a găsit serverul; un grup cu un titlu care începe cu textul căutat trece primul. */
function arrange(query: string, local: Option[], remote: Group[] = []): Group[] {
  const groups = [...(local.length ? [{ title: 'Pagini', items: local }] : []), ...remote]
  if (query === '') return groups
  const needle = normalize(query)
  const starts = (group: Group) => group.items.some((item) => normalize(item.title).startsWith(needle))
  return [...groups.filter(starts), ...groups.filter((group) => !starts(group))]
}

/**
 * Căutarea aplicației, într-o fereastră: paginile și, de la două caractere, datele de pe server
 * (comenzi, expedieri, numere auto …). Săgețile aleg, Enter deschide, Esc închide. Un Enter dat
 * înainte de răspunsul serverului (un cod scris repede sau citit cu scanerul) deschide primul
 * rezultat de îndată ce vine, dacă n-ai ales între timp altul.
 */
export function Palette({ onClose }: { onClose: () => void }) {
  const router = useRouter()
  const dialog = useRef<HTMLDialogElement>(null)
  const [query, setQuery] = useState('')
  const [groups, setGroups] = useState<Group[]>(() => arrange('', pages))
  const [message, setMessage] = useState('')
  const [busy, setBusy] = useState(false)
  const [selected, setSelected] = useState(0)
  const moved = useRef(false) // a ales cineva cu săgețile sau cu mouse-ul de la ultima tastare?
  const openWhenReady = useRef(false)
  const options = groups.flatMap((group) => group.items)

  // deschisă cât e pe ecran (închisă, o scoate din pagină cine a deschis-o: onClose)
  useEffect(() => {
    if (dialog.current && !dialog.current.open) dialog.current.showModal()
  }, [])

  const choose = useCallback(
    (option: Option | undefined) => {
      if (!option) return
      dialog.current?.close()
      openAddress(router, option.href)
    },
    [router],
  )

  // la fiecare tastă: paginile pe loc; de la două caractere, se caută și pe server (efectul de mai jos)
  function type(value: string) {
    const text = value.trim()
    const local = matchPages(text)
    setQuery(value)
    moved.current = false
    openWhenReady.current = false
    setSelected(0)
    setGroups(arrange(text, local))
    setMessage(local.length || text.length >= MIN_LENGTH ? '' : 'Scrie cel puțin două caractere.')
    setBusy(text.length >= MIN_LENGTH)
  }

  // căutarea pe server, după o pauză în tastare; una veche se oprește
  useEffect(() => {
    const text = query.trim()
    if (text.length < MIN_LENGTH) return
    const local = matchPages(text)
    const controller = new AbortController()
    const timer = window.setTimeout(async () => {
      try {
        const response = await getApiSearch({ q: text }, { signal: controller.signal })
        if (response.status !== 200) throw new Error('GET /api/search: răspuns neașteptat')
        const remote = response.data.groups.map((group) => ({
          title: group.title,
          items: group.hits.map((hit) => ({ title: hit.title, detail: hit.detail ?? '', hint: hit.hint ?? '', kbd: '', code: true, href: `/${hit.url}` })),
        }))
        const all = arrange(text, local, remote)
        setGroups(all)
        setMessage(all.length ? '' : `Nimic pentru „${text}”.`)
        if (openWhenReady.current) choose(all.flatMap((group) => group.items)[0])
      } catch (error) {
        if (controller.signal.aborted) return
        setMessage('Căutarea în date nu a răspuns. Încearcă din nou.')
        console.error(error)
      } finally {
        if (!controller.signal.aborted) setBusy(false)
      }
    }, DEBOUNCE_MS)
    return () => {
      window.clearTimeout(timer)
      controller.abort()
    }
  }, [query, choose])

  // rezultatul ales rămâne în vedere
  useEffect(() => {
    document.getElementById(`palette-option-${selected}`)?.scrollIntoView({ block: 'nearest' })
  }, [selected])

  function pick(index: number) {
    moved.current = true
    setSelected(index)
  }

  function onKeyDown(event: KeyboardEvent<HTMLInputElement>) {
    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault()
      if (options.length) pick((selected + (event.key === 'ArrowDown' ? 1 : -1) + options.length) % options.length)
    } else if (event.key === 'Enter' && !event.nativeEvent.isComposing) {
      event.preventDefault()
      if (busy && !moved.current) openWhenReady.current = true
      else choose(options[selected])
    }
  }

  // un clic pe fundalul din jurul ferestrei o închide
  function onDialogClick(event: MouseEvent<HTMLDialogElement>) {
    if (event.target === event.currentTarget) event.currentTarget.close()
  }

  // indicele primului rezultat din fiecare grup, în lista tuturor rezultatelor
  const firsts = groups.map((_, n) => groups.slice(0, n).reduce((count, group) => count + group.items.length, 0))

  return (
    <dialog ref={dialog} className={styles.palette} aria-label="Caută" onClose={onClose} onClick={onDialogClick}>
      <div className={styles.field}>
        <IconSearch size={18} aria-hidden="true" />
        <input
          type="text"
          className={styles.input}
          role="combobox"
          aria-expanded="true"
          aria-controls="palette-results"
          aria-autocomplete="list"
          aria-activedescendant={options.length ? `palette-option-${selected}` : undefined}
          aria-label="Caută o pagină sau un cod"
          placeholder="Caută o pagină, o comandă, un AWB, un număr auto…"
          autoComplete="off"
          spellCheck={false}
          autoFocus
          value={query}
          onChange={(event) => type(event.target.value)}
          onKeyDown={onKeyDown}
        />
        {busy && <span className={styles.busy}>Se caută…</span>}
      </div>
      <div className={styles.results} id="palette-results" role="listbox" aria-label="Rezultate">
        {groups.map((group, n) => (
          <div key={group.title} role="group" aria-labelledby={`palette-group-${n}`}>
            <div className={styles.group} id={`palette-group-${n}`}>
              {group.title}
            </div>
            {group.items.map((item, i) => {
              const at = firsts[n]! + i
              return (
                <div
                  key={`${item.href}-${at}`}
                  id={`palette-option-${at}`}
                  role="option"
                  aria-selected={at === selected}
                  className={styles.item}
                  onMouseMove={() => at !== selected && pick(at)}
                  onClick={() => choose(item)}
                >
                  <span aria-hidden="true">{item.icon && <item.icon size={16} />}</span>
                  <span className={item.code ? `${styles.title} ${styles.code}` : styles.title}>{item.title}</span>
                  <span className={styles.detail}>{item.detail}</span>
                  <span className={styles.hint}>{item.kbd ? <kbd className={styles.kbd}>{item.kbd}</kbd> : item.hint}</span>
                </div>
              )
            })}
          </div>
        ))}
        {message && <div className={styles.empty}>{message}</div>}
      </div>
      <div className={styles.foot}>
        <span>
          <kbd className={styles.kbd}>↑</kbd> <kbd className={styles.kbd}>↓</kbd> alegi
        </span>
        <span>
          <kbd className={styles.kbd}>Enter</kbd> deschizi
        </span>
        <span>
          <kbd className={styles.kbd}>Esc</kbd> închizi
        </span>
        <span>
          <kbd className={styles.kbd}>G</kbd> apoi litera: o pagină direct, de oriunde
        </span>
      </div>
    </dialog>
  )
}
