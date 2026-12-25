import { useMutation } from '@tanstack/react-query'
import { type ReactNode, useState } from 'react'
import { ApiError, mensajeDeError } from '../../../compartido/api/errores.ts'
import Dialogo from '../../../compartido/componentes/Dialogo.tsx'
import Campo from '../../../compartido/formularios/Campo.tsx'
import { enPesos } from '../../../compartido/montos/monto.ts'
import { type Factura, descartarFactura, reintentarTimbrado, timbrarFactura } from '../api.ts'
import { AMBIENTES, METODOS_DE_PAGO, enDiaYHora } from '../textos.ts'

const Falla = ({ error }: { error: Error | null }) =>
  error && (
    <p className="error" role="alert">
      {mensajeDeError(error)}
    </p>
  )

type PropsDeDialogo = { factura: Factura; onHecho: (factura: Factura) => void; onCancelar: () => void }

/** Lo que se va a timbrar, para revisarlo por última vez (RF-FAC-02). */
export function ConfirmarTimbrado({ factura, onHecho, onCancelar }: PropsDeDialogo) {
  // Una por diálogo: si se pierde la respuesta y se vuelve a oprimir, es la misma petición.
  const [clave] = useState(() => crypto.randomUUID())
  const timbrado = useMutation({ mutationFn: () => timbrarFactura(factura.id, clave), onSuccess: onHecho })
  const { cliente, pac, emision } = factura
  return (
    <Dialogo titulo="Timbrar factura" cerrable={!timbrado.isPending} onCerrar={onCancelar}>
      <dl className="datos">
        <dt>Cliente</dt>
        <dd>{cliente.nombreFiscal}</dd>
        <dt>RFC</dt>
        <dd>{cliente.rfc}</dd>
        <dt>Total</dt>
        <dd>{enPesos(factura.totales.total)}</dd>
        <dt>Pago</dt>
        <dd>{METODOS_DE_PAGO[factura.metodoPago]}</dd>
        {pac && (
          <>
            <dt>PAC</dt>
            <dd>
              {pac.nombre} ({AMBIENTES[pac.ambiente]})
            </dd>
          </>
        )}
      </dl>
      <p>
        {emision ? `Conserva su folio ${emision.folio} y lleva la fecha de hoy. ` : 'Toma el siguiente folio de su serie. '}
        Ya timbrada no se puede editar ni eliminar.
      </p>
      <Falla error={timbrado.error} />
      <div className="acciones">
        <button type="button" className="boton" disabled={timbrado.isPending} onClick={() => timbrado.mutate()}>
          {timbrado.isPending ? 'Timbrando…' : 'Sí, timbrar'}
        </button>
        <button type="button" className="boton-secundario" disabled={timbrado.isPending} onClick={onCancelar}>
          Cancelar
        </button>
      </div>
    </Dialogo>
  )
}

/** RF-FAC-11: exige decir por qué, para que el hueco en los folios se explique solo. */
export function ConfirmarDescarte({ factura, onHecho, onCancelar }: PropsDeDialogo) {
  const [motivo, setMotivo] = useState('')
  const descarte = useMutation({ mutationFn: () => descartarFactura(factura.id, motivo), onSuccess: onHecho })
  const delMotivo = descarte.error instanceof ApiError ? descarte.error.errores.motivo?.join(' ') : undefined
  return (
    <Dialogo titulo={`Descartar la factura ${factura.emision?.folio}`} cerrable={!descarte.isPending} onCerrar={onCancelar}>
      <form
        className="formulario"
        onSubmit={(e) => {
          e.preventDefault()
          descarte.mutate()
        }}
      >
        <p>Conserva su folio y se queda en el listado, pero ya no se podrá corregir ni timbrar.</p>
        <Campo etiqueta="Motivo" error={delMotivo}>
          {(c) => (
            <textarea
              {...c}
              value={motivo}
              onChange={(e) => setMotivo(e.target.value)}
              required
              rows={3}
              maxLength={500}
              readOnly={descarte.isPending}
            />
          )}
        </Campo>
        {!delMotivo && <Falla error={descarte.error} />}
        <div className="acciones">
          <button type="submit" className="boton peligro" disabled={descarte.isPending}>
            Sí, descartar
          </button>
          <button type="button" className="boton-secundario" disabled={descarte.isPending} onClick={onCancelar}>
            Cancelar
          </button>
        </div>
      </form>
    </Dialogo>
  )
}

function Reintentar({ factura, onHecho }: { factura: Factura; onHecho: (factura: Factura) => void }) {
  const reintento = useMutation({ mutationFn: () => reintentarTimbrado(factura.id), onSuccess: onHecho })
  return (
    <>
      <Falla error={reintento.error} />
      <div className="acciones">
        <button
          type="button"
          className="boton-secundario"
          disabled={reintento.isPending}
          onClick={() => reintento.mutate()}
        >
          Reintentar ahora
        </button>
      </div>
    </>
  )
}

/** Por qué todavía no está timbrada, en palabras de quien factura (RF-FAC-04). La hora ya termina en punto: «10:11 a.m.». */
function Situacion({ factura, corregida }: { factura: Factura; corregida: boolean }): ReactNode {
  const { estado, seguimiento } = factura
  if (!seguimiento) return null
  const { codigo, mensaje, pausa, proximoIntentoEn, venceEn } = seguimiento

  if (corregida) {
    return <p role="status">Correcciones guardadas. Falta timbrarla otra vez.</p>
  }
  if (estado === 'Rechazada') {
    return (
      <p className="error">
        El PAC no la timbró: {mensaje} {codigo && `(${codigo})`}
      </p>
    )
  }
  if (pausa) {
    return (
      <p className="error">
        El timbrado está detenido: {pausa} Arregla la cuenta con el PAC y reintenta, o guarda otras credenciales en
        Configuración › PAC.
      </p>
    )
  }
  if (estado === 'Vencida') {
    return proximoIntentoEn ? (
      <p className="error">
        Pasaron las 72 horas que da el SAT para timbrarla. Falta que el PAC confirme que no la timbró; se le vuelve a
        preguntar el {enDiaYHora(proximoIntentoEn)}
      </p>
    ) : (
      <p className="error">
        Pasaron las 72 horas que da el SAT y el PAC confirmó que no la timbró. Puedes timbrarla otra vez, con la fecha de hoy
        y su mismo folio.
      </p>
    )
  }
  if (mensaje && proximoIntentoEn && venceEn) {
    return (
      <p>
        {mensaje} No se sabe si alcanzó a timbrarla, así que se manda otra vez la misma: nunca se timbra dos veces. Próximo
        intento: {enDiaYHora(proximoIntentoEn)} Se insiste hasta el {enDiaYHora(venceEn)}
      </p>
    )
  }
  return <p role="status">Timbrando… Puedes salir de esta página: sigue sola.</p>
}

/** Cómo va el timbrado y, para quien timbra, qué puede hacer. */
export function SeguimientoDelTimbrado(props: {
  factura: Factura
  captura: boolean
  /** Ya se corrigió lo que el PAC rechazó. */
  corregida: boolean
  onCambio: (factura: Factura) => void
}) {
  const { factura, captura, corregida, onCambio } = props
  if (!factura.seguimiento) return null
  // Recién mandada no hace falta reintentar: todavía no ha fallado.
  const { proximoIntentoEn, pausa, mensaje } = factura.seguimiento
  const reintentable = proximoIntentoEn !== null && (pausa !== null || mensaje !== null || factura.estado === 'Vencida')
  const enOrden = factura.estado === 'PorTimbrar' ? pausa === null && mensaje === null : corregida
  return (
    <section className={enOrden ? 'aviso' : 'aviso atencion'} aria-label="Timbrado">
      <Situacion factura={factura} corregida={corregida} />
      {captura && reintentable && <Reintentar factura={factura} onHecho={onCambio} />}
    </section>
  )
}
