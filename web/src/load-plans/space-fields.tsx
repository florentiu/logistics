import type { Dispatch } from 'react'
import type { CargoSpace } from '../api/generated.ts'
import { Button } from '../components/ui/button.tsx'
import type { EditorAction, EditorState, SpaceField } from './load-plan-editor.ts'
import { NAME_MAX, spaceGroups } from './spaces.ts'

/** Un câmp numeric al spațiului (mm sau kg); gol: nescris. */
function Measure({ field, value, label, dispatch, ...rest }: { field: SpaceField; value: number | null; label: string; dispatch: Dispatch<EditorAction>; id?: string; placeholder?: string }) {
  return (
    <input
      type="number"
      className="form-control form-control-sm mono"
      min={1}
      step={1}
      aria-label={rest.id ? undefined : label}
      title={rest.id ? undefined : label.split(' ')[0]}
      value={value ?? ''}
      onChange={(event) => dispatch({ type: 'space', field, value: event.currentTarget.value === '' ? null : Number(event.currentTarget.value) })}
      {...rest}
    />
  )
}

/**
 * Spațiul simulării: numele ei, containerul sau camionul (din cele standard, cu valorile lor de pornire), apoi
 * interiorul, ușa (unde spațiul are una) și sarcina utilă ale celui primit, dacă sunt altele.
 */
export function SpaceFields({ state, spaces, dispatch }: { state: EditorState; spaces: CargoSpace[]; dispatch: Dispatch<EditorAction> }) {
  const { name, space } = state.draft
  const standard = spaces.find((each) => each.key === space.key)
  const truck = space.kind === 'truck'
  const hint =
    (truck
      ? 'Valorile din fișa unei semiremorci obișnuite; sarcina utilă: 40 t pe drum, minus tractorul și remorca.'
      : 'Interiorul și ușa: minimul ISO (IMO MSC.1/Circ.1498); sarcina utilă la 30.480 kg brut.') +
    (space.payload === null ? ' Sarcina utilă nu e în surse: scrie-o de pe plăcuța lui.' : '') +
    ' Scrie valorile celui primit, dacă le ai.'

  return (
    <>
      <header className="app-card-head">
        <h2 id="loadplan-space-title">Spațiul</h2>
      </header>
      <div className="loadplan-fields" role="group" aria-labelledby="loadplan-space-title">
        <div className="loadplan-field loadplan-field-wide">
          <label htmlFor="loadplan-name">Numele simulării</label>
          <input
            type="text"
            id="loadplan-name"
            className="form-control form-control-sm"
            value={name}
            maxLength={NAME_MAX}
            autoComplete="off"
            onChange={(event) => dispatch({ type: 'name', name: event.currentTarget.value })}
          />
        </div>
        <div className="loadplan-field loadplan-field-wide">
          <label htmlFor="loadplan-space">Container sau camion</label>
          <select
            id="loadplan-space"
            className="form-select form-select-sm"
            value={space.key}
            onChange={(event) => {
              const chosen = spaces.find((each) => each.key === event.currentTarget.value)
              if (chosen) dispatch({ type: 'standard', space: chosen })
            }}
          >
            {spaceGroups(spaces).map((group) => (
              <optgroup key={group.label} label={group.label}>
                {group.spaces.map((each) => (
                  <option key={each.key} value={each.key}>
                    {each.name}
                  </option>
                ))}
              </optgroup>
            ))}
          </select>
        </div>
        <fieldset className="loadplan-sizes">
          <legend>Interiorul (mm)</legend>
          <Measure field="length" value={space.length} label="Lungimea interiorului (mm)" dispatch={dispatch} />
          <span aria-hidden="true">×</span>
          <Measure field="width" value={space.width} label="Lățimea interiorului (mm)" dispatch={dispatch} />
          <span aria-hidden="true">×</span>
          <Measure field="height" value={space.height} label="Înălțimea interiorului (mm)" dispatch={dispatch} />
        </fieldset>
        {standard?.door && (
          <fieldset className="loadplan-sizes">
            <legend>Ușa (mm)</legend>
            <Measure field="doorWidth" value={space.door?.width ?? null} label="Lățimea ușii (mm)" dispatch={dispatch} />
            <span aria-hidden="true">×</span>
            <Measure field="doorHeight" value={space.door?.height ?? null} label="Înălțimea ușii (mm)" dispatch={dispatch} />
          </fieldset>
        )}
        <div className="loadplan-field">
          <label htmlFor="loadplan-payload">Sarcina utilă (kg)</label>
          <Measure field="payload" value={space.payload} label="Sarcina utilă (kg)" dispatch={dispatch} id="loadplan-payload" placeholder="nu se știe" />
        </div>
        <div className="loadplan-field loadplan-field-end">
          <Button type="button" variant="outline" size="sm" onClick={() => standard && dispatch({ type: 'standard', space: standard })}>
            Valorile standard
          </Button>
        </div>
        <p className="loadplan-hint loadplan-field-wide">{hint}</p>
      </div>
    </>
  )
}
