import styles from './not-found.module.css'

/** „Nu am găsit pagina”: o adresă pe care aplicația n-o are. */
export function NotFound() {
  return (
    <main className={styles.page}>
      <title>Nu am găsit pagina · Logistics</title>
      <section className={styles.card} aria-labelledby="not-found-title">
        <div className={styles.code}>Eroare 404</div>
        <h1 id="not-found-title" className={styles.title}>
          Nu am găsit pagina
        </h1>
        <p className={styles.text}>Adresa nu există sau a fost mutată.</p>
        <a className={styles.button} href="/">
          Înapoi la panou
        </a>
      </section>
    </main>
  )
}
