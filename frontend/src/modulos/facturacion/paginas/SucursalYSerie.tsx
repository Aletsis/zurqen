import { Controller, useFormContext, useWatch } from 'react-hook-form'
import Campo from '../../../compartido/formularios/Campo.tsx'
import type { Factura, SucursalParaFacturar } from '../api.ts'
import { conLaGuardada, seriePropuesta } from '../series.ts'

/** De dónde sale la factura y con qué serie. El folio es de su serie: ya emitida, no cambia ninguna de las dos (RF-FAC-11). */
export default function SucursalYSerie(props: { factura?: Factura; opciones: readonly SucursalParaFacturar[] }) {
  const { factura, opciones } = props
  const { control, register, setValue, formState } = useFormContext<{ sucursalId: string; serieId: string }>()
  const { errors } = formState
  const sucursalId = useWatch({ control, name: 'sucursalId' })
  const conFolio = Boolean(factura?.emision)
  const series = conLaGuardada(
    (opciones.find((s) => s.id === sucursalId)?.series ?? []).map((s) => ({ id: s.id, nombre: s.prefijo })),
    factura?.sucursal.id === sucursalId ? factura?.serie : undefined,
  )
  return (
    <>
      <Campo
        etiqueta="Sucursal"
        error={errors.sucursalId?.message}
        ayuda={conFolio && 'Ya tiene folio: conserva su sucursal y su serie.'}
      >
        {(c) => (
          <select
            {...c}
            {...register('sucursalId', {
              onChange: (e) => setValue('serieId', seriePropuesta(opciones.find((s) => s.id === e.target.value))),
            })}
            required
          >
            {conLaGuardada(opciones, factura?.sucursal).map((s) => (
              // Un select deshabilitado no se envía: se deja solo la opción que ya tiene.
              <option key={s.id} value={s.id} disabled={conFolio && s.id !== factura?.sucursal.id}>
                {s.nombre}
              </option>
            ))}
          </select>
        )}
      </Campo>
      <Campo
        etiqueta="Serie"
        error={errors.serieId?.message}
        ayuda={
          series.length === 0
            ? 'Esta sucursal no tiene series de facturas. Agrégalas en Configuración › Series de folios.'
            : factura?.emision
              ? `Conserva su folio: ${factura.emision.folio}.`
              : 'El folio se toma al timbrar.'
        }
      >
        {(c) => (
          <Controller
            control={control}
            name="serieId"
            render={({ field }) => (
              <select {...c} {...field} required>
                <option value="" disabled={conFolio}>
                  Elige una serie
                </option>
                {series.map((s) => (
                  <option key={s.id} value={s.id} disabled={conFolio && s.id !== factura?.serie.id}>
                    {s.nombre}
                  </option>
                ))}
              </select>
            )}
          />
        )}
      </Campo>
    </>
  )
}
