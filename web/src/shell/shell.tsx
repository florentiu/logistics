import { Link, Outlet, getRouteApi, useLocation, useRouterState } from '@tanstack/react-router'
import { useCallback, useEffect, useRef, useState, type MouseEvent } from 'react'
import { apiAddress } from '../api/http.ts'
import { Icon } from '../ui/icon.tsx'
import { Toasts } from '../ui/toasts.tsx'
import { Attention } from './attention.tsx'
import { home, pageAt, sections, shortcutOf, type Page } from './menu.ts'
import { Palette } from './palette.tsx'
import { useShortcuts } from './shortcuts.ts'
import { StatusBar } from './status-bar.tsx'
import { TitleActionsProvider } from './title-actions.tsx'

const app = getRouteApi('/_app')

const roles: Record<string, string> = { admin: 'Administrator', dispecer: 'Dispecer' }

// pe Mac, Cmd în loc de Ctrl
const searchKey = /Mac|iPhone|iPad/.test(navigator.userAgent) ? '⌘ K' : 'Ctrl K'

/** Inițialele numelui, pentru avatar: „Ana Test” → „AT”. */
function initials(name: string) {
  const parts = name.split(/[\s-]+/).filter(Boolean)
  return parts.length === 0
    ? '?'
    : parts
        .slice(0, 2)
        .map((part) => part[0]!.toUpperCase())
        .join('')
}

/** O pagină din panoul cu toate paginile: iconița, numele și scurtătura. */
function SwitcherLink({ page, current }: { page: Page; current: boolean }) {
  return (
    <Link to={page.to} aria-current={current ? 'page' : undefined} aria-keyshortcuts={shortcutOf(page)}>
      <Icon name={page.icon} />
      <span>{page.label}</span>
      <kbd className="kbd">{shortcutOf(page)}</kbd>
    </Link>
  )
}

/**
 * Fereastra aplicației: bara de sus (panoul cu toate paginile, firma, secțiunile, căutarea, ce e de
 * rezolvat, contul),
 * taburile secțiunii, pagina și bara de status, plus scurtăturile (G + literă, Ctrl K).
 */
export function Shell() {
  const { me, app: installation } = app.useRouteContext()
  const pathname = useLocation({ select: (location) => location.pathname })
  const navigating = useRouterState({ select: (state) => state.isLoading })
  const here = pageAt(pathname)
  const [heading, setHeading] = useState<HTMLDivElement | null>(null)
  const switcher = useRef<HTMLDivElement>(null)
  const switcherButton = useRef<HTMLButtonElement>(null)
  const [switcherAt, setSwitcherAt] = useState<string | null>(null)
  const showingSwitcher = switcherAt === pathname
  // căutarea e deschisă pe adresa pe care a fost deschisă: pe altă pagină (și înapoi/înainte), nu mai e
  const [searchedAt, setSearchedAt] = useState<string | null>(null)
  const searching = searchedAt === pathname
  const search = useCallback(() => {
    setSwitcherAt(null)
    setSearchedAt(pathname)
  }, [pathname])
  useShortcuts(search)

  useEffect(() => {
    if (!showingSwitcher) return
    const outside = (event: PointerEvent) => {
      if (event.target instanceof Node && !switcher.current?.contains(event.target) && !switcherButton.current?.contains(event.target)) {
        setSwitcherAt(null)
      }
    }
    const escape = (event: KeyboardEvent) => {
      if (event.key !== 'Escape') return
      setSwitcherAt(null)
      switcherButton.current?.focus()
    }
    document.addEventListener('pointerdown', outside)
    document.addEventListener('keydown', escape)
    return () => {
      document.removeEventListener('pointerdown', outside)
      document.removeEventListener('keydown', escape)
    }
  }, [showingSwitcher])

  // un clic pe o pagină din panou îl închide, și pe pagina de acum
  const leaveSwitcher = (event: MouseEvent<HTMLElement>) => {
    if (event.target instanceof Element && event.target.closest('a')) setSwitcherAt(null)
  }

  return (
    <div className={navigating ? 'app is-navigating' : 'app'}>
      <header className="shell" id="shell">
        <button
          type="button"
          ref={switcherButton}
          className="shell-btn"
          aria-controls="switcher"
          aria-expanded={showingSwitcher}
          title="Toate paginile"
          onClick={() => setSwitcherAt(showingSwitcher ? null : pathname)}
        >
          <Icon name="apps" />
          <span className="visually-hidden">Toate paginile</span>
        </button>
        <div id="switcher" hidden={!showingSwitcher} ref={switcher} className="shell-switcher" onClick={leaveSwitcher}>
          <section className="switcher-group">
            <h2>Acasă</h2>
            <p>Ce e de urmărit azi</p>
            <SwitcherLink page={home} current={pathname === '/'} />
          </section>
          {sections.map((section) => (
            <section key={section.title} className="switcher-group">
              <h2>{section.title}</h2>
              <p>{section.description}</p>
              {section.pages.map((page) => (
                <SwitcherLink key={page.label} page={page} current={here?.page === page} />
              ))}
            </section>
          ))}
        </div>

        {installation.company && (
          <Link to="/" className="shell-brand" aria-label={`Panou principal · ${installation.company}`}>
            <span className="shell-company" aria-hidden="true">
              {installation.company}
            </span>
          </Link>
        )}

        <nav className="shell-sections" aria-label="Secțiunile aplicației">
          {sections.map((section) => (
            <Link key={section.title} to={section.pages[0]!.to} className="shell-section" aria-current={here?.section === section}>
              {section.title}
            </Link>
          ))}
        </nav>

        <button type="button" className="shell-search" onClick={search} aria-label="Caută o pagină sau un cod" aria-keyshortcuts="Control+K Meta+K /">
          <Icon name="search" />
          <span className="shell-search-text">Caută o pagină sau un cod</span>
          <kbd className="kbd">{searchKey}</kbd>
        </button>
        {searching && <Palette onClose={() => setSearchedAt(null)} />}

        <Attention pathname={pathname} />

        <div className="dropdown">
          <button type="button" data-bs-toggle="dropdown" className="shell-user" aria-expanded="false" aria-label="Contul meu">
            <span className="avatar" aria-hidden="true">
              {initials(me.name)}
            </span>
            <span className="shell-user-text">
              <strong>{me.name}</strong>
              <span>{roles[me.role] ?? me.role}</span>
            </span>
            <Icon name="chevron-down" className="shell-chevron" />
          </button>
          <div className="dropdown-menu dropdown-menu-end account-menu">
            <div className="account-who">
              <strong>{me.name}</strong>
              <span>
                {me.email} · {roles[me.role] ?? me.role}
              </span>
            </div>
            <div className="dropdown-divider" />
            {/* ieșirea e a API-ului: închide sesiunea, și la furnizor, apoi trimite la login */}
            <form method="post" action={apiAddress('/logout')} className="m-0">
              <button type="submit" className="dropdown-item">
                Ieșire
              </button>
            </form>
          </div>
        </div>
      </header>

      <div className="tabbar" id="tabbar">
        {here && (
          <>
            <nav className="tabs" aria-label={`Paginile din ${here.section.title}`}>
              {here.section.pages.map((page) => (
                <Link
                  key={page.label}
                  to={page.to}
                  className="tab"
                  data-label={page.label}
                  title={`${page.label} · ${shortcutOf(page)}`}
                  aria-current={here.page === page ? 'page' : undefined}
                >
                  {page.label}
                </Link>
              ))}
            </nav>
          </>
        )}
        <div className="tabbar-heading" ref={setHeading}>
          <h1 className="tabbar-title">{here?.page.label ?? home.label}</h1>
        </div>
      </div>

      <main className="content" id="content" tabIndex={-1}>
        <TitleActionsProvider heading={heading}>
          <Outlet />
        </TitleActionsProvider>
      </main>

      <StatusBar app={installation} />
      <Toasts />
    </div>
  )
}
