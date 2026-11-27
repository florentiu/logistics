import { Link, Outlet, getRouteApi, useLocation } from '@tanstack/react-router'
import { IconApps, IconChevronDown, IconSearch } from '@tabler/icons-react'
import { useCallback, useEffect, useRef, useState, type MouseEvent } from 'react'
import { apiAddress } from '../api/http.ts'
import { Toasts } from '../ui/toasts.tsx'
import { Attention } from './attention.tsx'
import { home, pageAt, sections, shortcutOf, type Page } from './menu.ts'
import { Palette } from './palette.tsx'
import { useShortcuts } from './shortcuts.ts'
import { StatusBar } from './status-bar.tsx'
import styles from './shell.module.css'

const app = getRouteApi('/_app')

const roles: Record<string, string> = { admin: 'Administrator', dispecer: 'Dispecer' }

// pe Mac, Cmd în loc de Ctrl
const searchKey = /Mac|iPhone|iPad/.test(navigator.userAgent) ? '⌘ K' : 'Ctrl K'

/** Inițialele numelui, pentru avatar: „Ana Test” → „AT”. */
function initials(name: string) {
  const parts = name.split(/[\s-]+/).filter(Boolean)
  return parts.length === 0 ? '?' : parts.slice(0, 2).map((part) => part[0]!.toUpperCase()).join('')
}

/** O pagină din panoul cu toate paginile: iconița, numele și scurtătura. */
function SwitcherLink({ page, current }: { page: Page; current: boolean }) {
  return (
    <Link to={page.to} aria-current={current ? 'page' : undefined} aria-keyshortcuts={shortcutOf(page)}>
      <page.icon size={16} aria-hidden="true" />
      <span>{page.label}</span>
      <kbd className={styles.kbd}>{shortcutOf(page)}</kbd>
    </Link>
  )
}

// un popover deschis se închide; unul închis rămâne așa
const hide = (popover: HTMLElement | null) => {
  if (popover?.matches(':popover-open')) popover.hidePopover()
}

/**
 * Fereastra aplicației: bara de sus (panoul cu toate paginile, firma, secțiunile, căutarea, ce e de
 * rezolvat, contul),
 * taburile secțiunii, pagina și bara de status, plus scurtăturile (G + literă, Ctrl K).
 */
export function Shell() {
  const { me, app: installation } = app.useRouteContext()
  const pathname = useLocation({ select: (location) => location.pathname })
  const here = pageAt(pathname)
  const switcher = useRef<HTMLElement>(null)
  // căutarea e deschisă pe adresa pe care a fost deschisă: pe altă pagină (și înapoi/înainte), nu mai e
  const [searchedAt, setSearchedAt] = useState<string | null>(null)
  const searching = searchedAt === pathname
  const search = useCallback(() => {
    hide(switcher.current)
    setSearchedAt(pathname)
  }, [pathname])
  useShortcuts(search)

  // pe altă pagină, panoul se închide (și când se ajunge acolo din tastatură)
  useEffect(() => hide(switcher.current), [pathname])

  // un clic pe o pagină din panou îl închide, și pe pagina de acum
  const leaveSwitcher = (event: MouseEvent<HTMLElement>) => {
    if (event.target instanceof Element && event.target.closest('a')) hide(switcher.current)
  }

  return (
    <div className={styles.app}>
      <header className={styles.bar}>
        <button type="button" popoverTarget="switcher" className={styles.iconButton} aria-label="Toate paginile" title="Toate paginile">
          <IconApps size={18} aria-hidden="true" />
        </button>
        <nav id="switcher" popover="auto" ref={switcher} className={styles.switcher} aria-label="Toate paginile" onClick={leaveSwitcher}>
          <section className={styles.group}>
            <h2>Acasă</h2>
            <p>Ce e de urmărit azi</p>
            <SwitcherLink page={home} current={pathname === '/'} />
          </section>
          {sections.map((section) => (
            <section key={section.title} className={styles.group}>
              <h2>{section.title}</h2>
              <p>{section.description}</p>
              {section.pages.map((page) => (
                <SwitcherLink key={page.label} page={page} current={here?.page === page} />
              ))}
            </section>
          ))}
        </nav>

        {installation.company && (
          <Link to="/" className={styles.brand} aria-label={`Panou principal · ${installation.company}`}>
            <span className={styles.company}>{installation.company}</span>
          </Link>
        )}

        <nav className={styles.sections} aria-label="Secțiunile aplicației">
          {sections.map((section) => (
            <Link key={section.title} to={section.pages[0]!.to} className={styles.section} aria-current={here?.section === section}>
              {section.title}
            </Link>
          ))}
        </nav>

        <button type="button" className={styles.search} onClick={search} aria-label="Caută o pagină sau un cod" aria-keyshortcuts="Control+K Meta+K /">
          <IconSearch size={16} aria-hidden="true" />
          <span className={styles.searchText}>Caută o pagină sau un cod</span>
          <kbd className={styles.searchKey}>{searchKey}</kbd>
        </button>
        {searching && <Palette onClose={() => setSearchedAt(null)} />}

        <Attention pathname={pathname} buttonClassName={styles.iconButton} />

        <button type="button" popoverTarget="account" className={styles.user} aria-label="Contul meu">
          <span className={styles.avatar} aria-hidden="true">
            {initials(me.name)}
          </span>
          <span className={styles.userText}>
            <strong>{me.name}</strong>
            <span>{roles[me.role] ?? me.role}</span>
          </span>
          <IconChevronDown className={styles.chevron} size={14} aria-hidden="true" />
        </button>
        <div id="account" popover="auto" className={styles.account}>
          <div className={styles.who}>
            <strong>{me.name}</strong>
            <span>
              {me.email} · {roles[me.role] ?? me.role}
            </span>
          </div>
          <hr />
          {/* ieșirea e a API-ului: închide sesiunea, și la furnizor, apoi trimite la login */}
          <form method="post" action={apiAddress('/logout')}>
            <button type="submit" className={styles.item}>
              Ieșire
            </button>
          </form>
        </div>
      </header>

      <div className={styles.tabbar}>
        {here && (
          <>
            <nav className={styles.tabs} aria-label={`Paginile din ${here.section.title}`}>
              {here.section.pages.map((page) => (
                <Link
                  key={page.label}
                  to={page.to}
                  className={styles.tab}
                  data-label={page.label}
                  title={`${page.label} · ${shortcutOf(page)}`}
                  aria-current={here.page === page ? 'page' : undefined}
                >
                  {page.label}
                </Link>
              ))}
            </nav>
            <h1 className={styles.title}>{here.page.label}</h1>
          </>
        )}
      </div>

      <main className={styles.content}>
        <Outlet />
      </main>

      <StatusBar app={installation} />
      <Toasts />
    </div>
  )
}
