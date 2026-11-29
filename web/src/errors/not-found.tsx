import { Link } from '@tanstack/react-router'
import { useTranslation } from 'react-i18next'
import { Button } from '../components/ui/button.tsx'

/** „Nu am găsit pagina”: o adresă pe care aplicația n-o are. */
export function NotFound() {
  const { t } = useTranslation()
  return (
    <main className="auth-page">
      <title>{`${t('notFound.title')} · Logistics`}</title>
      <section className="auth-card" aria-labelledby="not-found-title">
        <div className="card-body p-4">
          <div className="caps mb-2">{t('notFound.code')}</div>
          <h1 id="not-found-title" className="h5 mb-2">
            {t('notFound.title')}
          </h1>
          <p className="text-body-secondary mb-4">{t('notFound.text')}</p>
          <Button asChild >
            <Link to="/">
              {t('notFound.home')}
            </Link>
          </Button>
        </div>
      </section>
    </main>
  )
}
