import { Link, useNavigate } from '@tanstack/react-router'
import { useEffect, useRef, useState } from 'react'
import { useGetApiContainersMapSuspense } from '../api/generated.ts'
import { Button } from '../components/ui/button.tsx'
import { TitleActions } from '../shell/title-actions.tsx'
import { count } from '../ui/format.ts'
import { createContainersMap, type ContainersMap } from './containers-map.ts'

/**
 * Harta containerelor pe drum. Pe mare, locul e estimat, pe drumul dintre portul de plecare și următorul; în port,
 * e portul. Harta se face la intrarea pe pagină și se închide la plecare; Leaflet se încarcă doar aici.
 */
export function ContainersMapPage() {
  const { data } = useGetApiContainersMapSuspense() // încărcată deja de rută
  const navigate = useNavigate()
  const host = useRef<HTMLDivElement>(null)
  const [map, setMap] = useState<ContainersMap | null>(null)

  // harta e a paginii: se face când apare elementul ei și se închide când pleacă
  useEffect(() => {
    const created = createContainersMap(host.current!, (number) => void navigate({ to: '/containers/$number', params: { number } }))
    setMap(created)
    return () => created.destroy()
  }, [navigate])

  useEffect(() => map?.draw(data), [map, data])

  return (
    <div className="containers-map-page">
      <title>Harta containerelor · Logistics</title>
      <TitleActions>
        <Button asChild variant="outline" size="sm">
          <Link to="/containers">
            Toate containerele
          </Link>
        </Button>
      </TitleActions>
      <div className="page-toolbar">
        <span className="small text-body-secondary" role="status">
          {data.containers.length === 0 ? 'Niciun container pe drum cu locul știut încă.' : `${count(data.containers.length, 'container', 'containere')} pe hartă`}
        </span>
      </div>
      <section className="app-card containers-map-card" aria-label="Harta containerelor">
        <div className="containers-map" ref={host} />
      </section>
      <p className="form-text">
        Pe mare, locul e estimat: pe drumul dintre portul de plecare și următorul, după ora plecării și sosirea așteptată. În port, e portul. Drumurile pe mare:
        Eurostat SeaRoute (MARNET).
      </p>
    </div>
  )
}
