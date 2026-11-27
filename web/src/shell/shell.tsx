import { Outlet, getRouteApi, useLocation, useRouter, useRouterState } from '@tanstack/react-router'
import { Dropdown } from 'bootstrap'
import { Fragment, useCallback, useEffect, useLayoutEffect, useRef, useState, type MouseEvent } from 'react'
import { apiAddress } from '../api/http.ts'
import { Icon } from '../ui/icon.tsx'
import { Toasts } from '../ui/toasts.tsx'
import { AddressLink } from './address-link.tsx'
import { Attention } from './attention.tsx'
import { home, pageAt, sections, shortcutOf, type Page } from './menu.ts'
import { Palette } from './palette.tsx'
import { useShortcuts } from './shortcuts.ts'
import { StatusBar } from './status-bar.tsx'
import { TitleActionsProvider } from './title-actions.tsx'

const app = getRouteApi('/_app')
const barSections = sections.filter((section) => section.inShellBar)
const accountSections = sections.filter((section) => !section.inShellBar)

const roles: Record<string, string> = { admin: 'Administrator', dispecer: 'Dispecer' }
const letters = typeof Intl.Segmenter === 'function' ? new Intl.Segmenter('ro', { granularity: 'grapheme' }) : undefined

// pe Mac, Cmd în loc de Ctrl
const searchKey = /Mac|iPhone|iPad/.test(navigator.userAgent) ? '⌘ K' : 'Ctrl K'

/** Inițialele numelui, pentru avatar: „Ana Test” → „AT”. */
function initials(name: string) {
  return (
    name
      .split(/[\s._@-]+/)
      .filter(Boolean)
      .slice(0, 2)
      .map((part) => letters?.segment(part).containing(0)?.segment ?? Array.from(part)[0])
      .join('')
      .toUpperCase() || '?'
  )
}

/** O pagină din panoul cu toate paginile: iconița, numele și scurtătura. */
function SwitcherLink({ page, section, current }: { page: Page; section?: string; current: boolean }) {
  return (
    <AddressLink href={page.href} data-page={page.label} data-section={section} data-key={page.key} aria-current={current ? 'page' : 'false'}>
      <Icon name={page.icon} />
      <span>{page.label}</span>
      <kbd className="kbd">{shortcutOf(page)}</kbd>
    </AddressLink>
  )
}

/**
 * Fereastra aplicației: bara de sus (panoul cu toate paginile, firma, secțiunile, căutarea, ce e de
 * rezolvat, contul),
 * taburile secțiunii, pagina și bara de status, plus scurtăturile (G + literă, Ctrl K).
 */
export function Shell() {
  const { me, app: installation } = app.useRouteContext()
  const router = useRouter()
  const pathname = useLocation({ select: (location) => location.pathname })
  const navigating = useRouterState({ select: (state) => state.isLoading })
  const here = pageAt(pathname)
  const [heading, setHeading] = useState<HTMLDivElement | null>(null)
  const tabbar = useRef<HTMLDivElement>(null)
  const accountButton = useRef<HTMLButtonElement>(null)
  const switcher = useRef<HTMLDivElement>(null)
  const switcherButton = useRef<HTMLButtonElement>(null)
  const focusSwitcher = useRef(false)
  const [showingSwitcher, setShowingSwitcher] = useState(false)
  // căutarea e deschisă pe adresa pe care a fost deschisă: pe altă pagină (și înapoi/înainte), nu mai e
  const [searchedAt, setSearchedAt] = useState<string | null>(null)
  const searching = searchedAt === pathname
  const search = useCallback(() => {
    setShowingSwitcher(false)
    setSearchedAt(pathname)
  }, [pathname])
  const closeSwitcher = useCallback(() => setShowingSwitcher(false), [])
  useShortcuts(search, closeSwitcher)
  useEffect(() => router.subscribe('onResolved', closeSwitcher), [router, closeSwitcher])

  useLayoutEffect(() => {
    if (!showingSwitcher || !focusSwitcher.current) return
    const panel = switcher.current
    const link = panel?.querySelector<HTMLAnchorElement>('[aria-current="page"]') ?? panel?.querySelector('a')
    link?.focus()
    focusSwitcher.current = false
  }, [showingSwitcher])

  useLayoutEffect(() => {
    const bar = tabbar.current!
    let width = bar.clientWidth
    const reveal = () => bar.querySelector('.tab[aria-current="page"]')?.scrollIntoView({ block: 'nearest', inline: 'nearest' })
    reveal()
    const resize = new ResizeObserver(() => {
      if (bar.clientWidth === width) return
      width = bar.clientWidth
      reveal()
    })
    resize.observe(bar)
    return () => resize.disconnect()
  }, [pathname])

  useEffect(() => {
    const button = accountButton.current!
    return () => {
      const dropdown = Dropdown.getInstance(button)
      dropdown?.hide()
      dropdown?.dispose()
    }
  }, [pathname])

  useEffect(() => {
    if (!showingSwitcher) return
    const outside = (event: Event) => {
      if (event.target instanceof Node && !switcher.current?.contains(event.target) && !switcherButton.current?.contains(event.target)) {
        closeSwitcher()
      }
    }
    const escape = (event: KeyboardEvent) => {
      if (event.defaultPrevented || event.isComposing || event.key !== 'Escape') return
      closeSwitcher()
      switcherButton.current?.focus()
    }
    document.addEventListener('click', outside)
    document.addEventListener('keydown', escape)
    return () => {
      document.removeEventListener('click', outside)
      document.removeEventListener('keydown', escape)
    }
  }, [showingSwitcher, closeSwitcher])

  // un clic pe o pagină din panou îl închide, și pe pagina de acum
  const leaveSwitcher = (event: MouseEvent<HTMLElement>) => {
    if (event.target instanceof Element && event.target.closest('a')) closeSwitcher()
  }

  return (
    <div className={navigating ? 'app is-navigating' : 'app'}>
      <header className="shell" id="shell">
        <button
          type="button"
          ref={switcherButton}
          className="shell-btn"
          data-shell-toggle="switcher"
          aria-controls="switcher"
          aria-expanded={showingSwitcher}
          title="Toate paginile"
          onClick={(event) => {
            focusSwitcher.current = event.detail === 0
            setShowingSwitcher(!showingSwitcher)
          }}
        >
          <Icon name="apps" />
          <span className="visually-hidden">Toate paginile</span>
        </button>
        {installation.company && (
          <AddressLink
            href={home.href}
            className="shell-brand"
            aria-label={`${home.label} · ${installation.company}`}
            title={`${home.label} · ${shortcutOf(home)}`}
          >
            <span className="shell-company" aria-hidden="true">
              {installation.company}
            </span>
          </AddressLink>
        )}

        <nav className="shell-sections" aria-label="Secțiunile aplicației">
          {barSections.map((section) => (
            <AddressLink key={section.title} href={section.pages[0].href} className="shell-section" aria-current={here?.section === section}>
              {section.title}
            </AddressLink>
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
          <button ref={accountButton} type="button" data-bs-toggle="dropdown" className="shell-user" aria-expanded="false" aria-label="Contul meu">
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
            {accountSections.map((section) => (
              <Fragment key={section.title}>
                <div className="dropdown-divider" />
                <h2 className="dropdown-header">{section.title}</h2>
                {section.pages.map((page) => (
                  <AddressLink
                    key={page.href}
                    href={page.href}
                    className={here?.page === page ? 'dropdown-item is-current' : 'dropdown-item'}
                    aria-current={here?.page === page ? 'page' : 'false'}
                  >
                    <Icon name={page.icon} />
                    {page.label}
                  </AddressLink>
                ))}
              </Fragment>
            ))}
            <div className="dropdown-divider" />
            {/* ieșirea e a API-ului: închide sesiunea, și la furnizor, apoi trimite la login */}
            <form method="post" action={apiAddress('/logout')} className="m-0">
              <button type="submit" className="dropdown-item">
                Ieșire
              </button>
            </form>
          </div>
        </div>

        <div className="shell-switcher" id="switcher" hidden={!showingSwitcher} ref={switcher} onClick={leaveSwitcher}>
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
                <SwitcherLink key={page.href} page={page} section={section.title} current={here?.page === page} />
              ))}
            </section>
          ))}
        </div>
      </header>

      <div className="tabbar" id="tabbar" ref={tabbar}>
        {here && (
          <nav className="tabs" aria-label={`Paginile din ${here.section.title}`}>
            {here.section.pages.map((page) => (
              <AddressLink
                key={page.href}
                href={page.href}
                className="tab"
                data-label={page.label}
                title={`${page.label} · ${shortcutOf(page)}`}
                aria-current={here.page === page ? 'page' : 'false'}
              >
                {page.label}
              </AddressLink>
            ))}
          </nav>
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
