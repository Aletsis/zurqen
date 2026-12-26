import type { SucursalParaFacturar } from './api.ts'

/** La predeterminada de la sucursal, si tiene. */
export const seriePropuesta = (sucursal?: SucursalParaFacturar) => sucursal?.series.find((s) => s.predeterminada)?.id ?? ''

/** Una sucursal o serie que la factura ya tenía y hoy no se puede elegir: se muestra para no cambiarla sin avisar. */
export const conLaGuardada = (
  visibles: readonly { id: string; nombre: string }[],
  guardada?: { id: string; nombre: string },
) =>
  guardada && !visibles.some((o) => o.id === guardada.id)
    ? [...visibles, { id: guardada.id, nombre: `${guardada.nombre} (desactivada)` }]
    : visibles
