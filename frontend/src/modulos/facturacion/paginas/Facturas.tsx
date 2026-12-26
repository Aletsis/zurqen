import { Navigate, Route, Routes } from 'react-router-dom'
import { useSesion } from '../../../compartido/sesion/contexto.ts'
import { tieneAlguno } from '../../../compartido/sesion/permisos.ts'
import { RUTA_FACTURAS } from '../textos.ts'
import FacturaAbierta, { FacturaGlobalNueva, FacturaNueva } from './FacturaAbierta.tsx'
import ListaDeFacturas from './ListaDeFacturas.tsx'

/** RF-FAC-01 (S3, PR 2): Facturación › Facturas. Verlas exige VerFacturas; capturarlas, Timbrar. */
export default function Facturas() {
  const { estado } = useSesion()
  const captura = estado.tipo === 'con-sesion' && tieneAlguno(estado.sesion, ['Timbrar'])
  return (
    <Routes>
      <Route index element={<ListaDeFacturas captura={captura} />} />
      {captura && <Route path="nueva" element={<FacturaNueva />} />}
      {captura && <Route path="nueva-global" element={<FacturaGlobalNueva />} />}
      <Route path=":id" element={<FacturaAbierta captura={captura} />} />
      <Route path="*" element={<Navigate to={RUTA_FACTURAS} replace />} />
    </Routes>
  )
}
