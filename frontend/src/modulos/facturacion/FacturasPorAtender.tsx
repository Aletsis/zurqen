import { useQueryClient } from '@tanstack/react-query'
import { useEffect } from 'react'
import { useLocation } from 'react-router-dom'
import { useSesion } from '../../compartido/sesion/contexto.ts'
import { tieneAlguno } from '../../compartido/sesion/permisos.ts'
import { FACTURAS, useAvisosDeTimbrado } from './consultas.ts'

/** El contador del menú (RF-FAC-11): cuántas facturas necesitan atención. Se actualiza en cada cambio de página. */
export default function FacturasPorAtender() {
  const { estado } = useSesion()
  const { pathname } = useLocation()
  const consultas = useQueryClient()
  const avisos = useAvisosDeTimbrado(
    estado.tipo === 'con-sesion' && tieneAlguno(estado.sesion, ['VerFacturas', 'Timbrar']),
  )

  useEffect(() => {
    void consultas.invalidateQueries({ queryKey: [...FACTURAS, 'avisos'] }, { cancelRefetch: false })
  }, [consultas, pathname])

  if (!avisos?.porAtender) return null
  return (
    <span className="etiqueta contador">
      {avisos.porAtender}
      <span className="solo-lectores"> por atender</span>
    </span>
  )
}
