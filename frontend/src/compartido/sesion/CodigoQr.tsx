import { useMemo } from 'react'
import { encode } from 'uqr'

/**
 * Dibuja un texto como código QR en SVG, en el navegador (S1, D6): la clave del segundo factor nunca sale a un
 * servicio externo para generar la imagen.
 */
export default function CodigoQr({ texto, etiqueta }: { texto: string; etiqueta: string }) {
  const { tamano, trazo } = useMemo(() => {
    const { size, data } = encode(texto, { ecc: 'M', border: 2 })
    // Un cuadro de 1×1 por cada módulo oscuro, todos en un solo trazo.
    const cuadros = data.flatMap((fila, y) => fila.flatMap((oscuro, x) => (oscuro ? [`M${x} ${y}h1v1h-1z`] : [])))
    return { tamano: size, trazo: cuadros.join('') }
  }, [texto])

  return (
    <svg className="qr" role="img" aria-label={etiqueta} viewBox={`0 0 ${tamano} ${tamano}`} shapeRendering="crispEdges">
      <rect width={tamano} height={tamano} fill="#fff" />
      <path d={trazo} fill="#000" />
    </svg>
  )
}
