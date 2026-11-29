import { Button } from '../components/ui/button.tsx'
import { Icon } from '../ui/icon.tsx'
import { getRouteApi } from '@tanstack/react-router'
import { useGetApiLoginSuspense } from '../api/generated.ts'
import { apiAddress } from '../api/http.ts'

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
    <main className="auth-page login-page">
      <title>Autentificare · Logistics</title>
      <div className="auth-card login-card">
        <div className="login-content">
          {login.company && <div className="auth-brand">{login.company}</div>}
          <h1 id="login-title">Autentificare</h1>
          <p className="login-description">Vei continua la Microsoft Entra ID pentru autentificare.</p>
          {login.error && (
            <p className="alert alert-danger small" role="alert">
              {login.error}
            </p>
          )}
          <form action={action} method="post">
            <Button type="submit" className="login-submit">
              <span>Intră cu contul firmei</span>
              <Icon name="chevron-right" />
            </Button>
          </form>
        </div>
        <p className="login-support">Pentru acces, contactează echipa IT a companiei.</p>
      </div>
    </main>
  )
}
