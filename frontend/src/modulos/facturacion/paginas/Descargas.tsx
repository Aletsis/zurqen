import { useMutation } from '@tanstack/react-query'
import { mensajeDeError } from '../../../compartido/api/errores.ts'
import { descargar } from '../../../compartido/archivos/descargar.ts'
import { type Factura, type FormatoDeFactura, obtenerArchivo } from '../api.ts'

/** El PDF para entregar y el XML, que es el documento legal (RF-FAC-06). Solo de una timbrada. */
export default function Descargas({ factura }: { factura: Factura }) {
  const descarga = useMutation({
    mutationFn: async (formato: FormatoDeFactura) =>
      descargar(
        await obtenerArchivo(factura.id, formato),
        `${factura.emision?.folio}_${factura.timbre?.uuid.toUpperCase()}.${formato}`,
      ),
  })
  const enCurso = descarga.isPending ? descarga.variables : null
  return (
    <>
      <div className="acciones">
        <button type="button" className="boton" disabled={descarga.isPending} onClick={() => descarga.mutate('pdf')}>
          {enCurso === 'pdf' ? 'Descargando…' : 'Descargar PDF'}
        </button>
        <button
          type="button"
          className="boton-secundario"
          disabled={descarga.isPending}
          onClick={() => descarga.mutate('xml')}
        >
          {enCurso === 'xml' ? 'Descargando…' : 'Descargar XML'}
        </button>
      </div>
      {descarga.error && (
        <p className="error" role="alert">
          {mensajeDeError(descarga.error)}
        </p>
      )}
    </>
  )
}
