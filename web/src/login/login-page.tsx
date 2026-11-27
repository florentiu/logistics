import { getRouteApi } from '@tanstack/react-router'
import { IconChevronRight } from '@tabler/icons-react'
import { useGetApiLoginSuspense } from '../api/generated.ts'
import { apiAddress } from '../api/http.ts'
import styles from './login-page.module.css'

const route = getRouteApi('/login')

/**
 * Login-ul: numele firmei, ce n-a mers la intrarea de dinainte și butonul spre contul firmei (Microsoft
 * Entra ID), prin API (/login/sso), care trimite înapoi la pagina cerută înainte de login.
 */
export function LoginPage() {
  const { ReturnUrl, error } = route.useSearch()
  const { data: login } = useGetApiLoginSuspense({ error }) // încărcat deja de rută
  const action = apiAddress('/login/sso' + (ReturnUrl ? `?ReturnUrl=${encodeURIComponent(ReturnUrl)}` : ''))

  return (
    <main className={styles.page}>
      <title>Autentificare · Logistics</title>
      <section className={styles.card} aria-labelledby="login-title">
        <div className={styles.content}>
          {login.company && <div className={styles.company}>{login.company}</div>}
          <h1 id="login-title" className={styles.title}>
            Autentificare
          </h1>
          <p className={styles.text}>Vei continua la Microsoft Entra ID pentru autentificare.</p>
          {login.error && (
            <p className={styles.error} role="alert">
              {login.error}
            </p>
          )}
          <form action={action} method="post">
            <button type="submit" className={styles.submit}>
              <span>Intră cu contul firmei</span>
              <IconChevronRight size={16} aria-hidden="true" />
            </button>
          </form>
        </div>
        <p className={styles.support}>Pentru acces, contactează echipa IT a companiei.</p>
      </section>
    </main>
  )
}
