import { Link, Outlet, getRouteApi, useLocation } from '@tanstack/react-router'
import { IconChevronDown } from '@tabler/icons-react'
import type { AnchorHTMLAttributes } from 'react'
import { administration, pageAt, sections, type Page } from './menu.ts'
import styles from './shell.module.css'

const root = getRouteApi('__root__')

const roles: Record<string, string> = { admin: 'Administrator', dispecer: 'Dispecer' }

/** Inițialele numelui, pentru avatar: „Ana Test” → „AT”. */
function initials(name: string) {
  const parts = name.split(/[\s-]+/).filter(Boolean)
  return parts.length === 0 ? '?' : parts.slice(0, 2).map((part) => part[0]!.toUpperCase()).join('')
}

/** Linkul unei pagini: prin router, dacă e în React; altfel o deschide browserul (pagina Razor). */
function PageLink({ page, ...props }: { page: Page } & AnchorHTMLAttributes<HTMLAnchorElement>) {
  return 'to' in page ? <Link to={page.to} {...props} /> : <a href={page.href} {...props} />
}

/** Fereastra aplicației: bara de sus (firma, secțiunile, contul), taburile secțiunii și pagina. */
export function Shell() {
  const { me, app, antiforgery } = root.useRouteContext()
  const here = pageAt(useLocation({ select: (location) => location.pathname }))

  return (
    <div className={styles.app}>
      <header className={styles.bar}>
        {app.company && (
          <a href="/" className={styles.brand} aria-label={`Panou principal · ${app.company}`}>
            <span className={styles.company}>{app.company}</span>
          </a>
        )}

        <nav className={styles.sections} aria-label="Secțiunile aplicației">
          {sections.map((section) => (
            <PageLink key={section.title} page={section.pages[0]!} className={styles.section} aria-current={here?.section === section}>
              {section.title}
            </PageLink>
          ))}
        </nav>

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
          <h2>{administration.title}</h2>
          {administration.pages.map((page) => (
            <PageLink key={page.label} page={page} className={styles.item} aria-current={here?.page === page ? 'page' : undefined}>
              <page.icon size={14} aria-hidden="true" />
              {page.label}
            </PageLink>
          ))}
          <hr />
          <form method="post" action="/logout">
            <input type="hidden" name={antiforgery.formFieldName} value={antiforgery.token} />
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
                <PageLink
                  key={page.label}
                  page={page}
                  className={styles.tab}
                  data-label={page.label}
                  aria-current={here.page === page ? 'page' : undefined}
                >
                  {page.label}
                </PageLink>
              ))}
            </nav>
            <h1 className={styles.title}>{here.page.label}</h1>
          </>
        )}
      </div>

      <main className={styles.content}>
        <Outlet />
      </main>
    </div>
  )
}
