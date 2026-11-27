import { Link } from '@tanstack/react-router'
import { useTranslation } from 'react-i18next'
import styles from './not-found.module.css'

/** „Nu am găsit pagina”: o adresă pe care aplicația n-o are. */
export function NotFound() {
  const { t } = useTranslation()
  return (
    <div className={styles.page}>
      <title>{`${t('notFound.title')} · Logistics`}</title>
      <section className={styles.card} aria-labelledby="not-found-title">
        <div className={styles.code}>{t('notFound.code')}</div>
        <h1 id="not-found-title" className={styles.title}>
          {t('notFound.title')}
        </h1>
        <p className={styles.text}>{t('notFound.text')}</p>
        <Link className={styles.button} to="/">
          {t('notFound.home')}
        </Link>
      </section>
    </div>
  )
}
