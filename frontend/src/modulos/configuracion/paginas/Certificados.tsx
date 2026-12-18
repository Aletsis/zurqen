import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { mensajeDeError } from '../../../compartido/api/errores.ts'
import {
  type Certificado,
  type Certificados as CertificadosEnUso,
  CONSULTA_DE_CERTIFICADOS,
  obtenerCertificados,
} from '../../../compartido/certificados/api.ts'
import { avisoDeVigencia, formatearDia } from '../../../compartido/certificados/vigencia.ts'
import Campo from '../../../compartido/formularios/Campo.tsx'
import { mostrarErrores } from '../../../compartido/formularios/errores.ts'
import { type TipoDeCertificado, subirCertificado } from '../api.ts'

type Tarjeta = {
  tipo: TipoDeCertificado
  clave: keyof CertificadosEnUso
  nombre: string
  conArticulo: string
  para: string
  falta: string
  guardado: string
}

const TARJETAS: readonly Tarjeta[] = [
  {
    tipo: 'csd',
    clave: 'csd',
    nombre: 'CSD',
    conArticulo: 'El CSD',
    para: 'El Certificado de Sello Digital sella las facturas de la empresa.',
    falta: 'La empresa todavía no tiene CSD: hace falta para facturar.',
    guardado: 'CSD guardado.',
  },
  {
    tipo: 'efirma',
    clave: 'eFirma',
    nombre: 'e.firma',
    conArticulo: 'La e.firma',
    para: 'ZURQEN la usa solo para entrar a los servicios del SAT, como descargar las facturas de proveedores.',
    falta: 'La empresa todavía no tiene e.firma: hace falta para descargar del SAT.',
    guardado: 'e.firma guardada.',
  },
]

type Formulario = { certificado: FileList; llave: FileList; contrasena: string }

/** El certificado en uso, su vigencia y el formulario para subirlo o reemplazarlo. */
function TarjetaDeCertificado({ tarjeta, enUso }: { tarjeta: Tarjeta; enUso: Certificado | null }) {
  const { tipo, clave, nombre, conArticulo, para, falta, guardado } = tarjeta
  const titulo = `titulo-${tipo}`
  const consultas = useQueryClient()
  const [error, setError] = useState<string | null>(null)
  const [listo, setListo] = useState(false)
  const form = useForm<Formulario>({ defaultValues: { contrasena: '' } })
  const { errors, isSubmitting } = form.formState
  const aviso = enUso && avisoDeVigencia(conArticulo, enUso)

  const guardar = form.handleSubmit(async ({ certificado, llave, contrasena }) => {
    setError(null)
    setListo(false)
    try {
      const nuevo = await subirCertificado(tipo, certificado[0], llave[0], contrasena)
      consultas.setQueryData<CertificadosEnUso>(CONSULTA_DE_CERTIFICADOS, (previos) =>
        previos && { ...previos, [clave]: nuevo },
      )
      // Vacía también la contraseña y los archivos elegidos: no deben quedarse en la página.
      form.reset()
      setListo(true)
    } catch (e) {
      setError(mostrarErrores(e, ['certificado', 'llave', 'contrasena'], form.setError))
    }
  })

  return (
    <section className="card" aria-labelledby={titulo}>
      <h2 id={titulo}>{nombre}</h2>
      <p className="nota">{para}</p>
      {enUso ? (
        <dl className="datos">
          <dt>Número de certificado</dt>
          <dd>{enUso.numero}</dd>
          <dt>RFC</dt>
          <dd>{enUso.rfc}</dd>
          <dt>Vigencia</dt>
          <dd>
            Del {formatearDia(enUso.vigenteDesde)} al {formatearDia(enUso.vigenteHasta)}
          </dd>
        </dl>
      ) : (
        <p>{falta}</p>
      )}
      {aviso && <p className="error">{aviso}</p>}
      <form className="formulario" aria-label={`Subir ${nombre}`} onSubmit={(e) => void guardar(e)}>
        <Campo etiqueta="Certificado (.cer)" error={errors.certificado?.message}>
          {(control) => (
            <input {...control} {...form.register('certificado')} type="file" accept=".cer" required />
          )}
        </Campo>
        <Campo etiqueta="Llave privada (.key)" error={errors.llave?.message}>
          {(control) => <input {...control} {...form.register('llave')} type="file" accept=".key" required />}
        </Campo>
        <Campo
          etiqueta="Contraseña de la llave privada"
          error={errors.contrasena?.message}
          ayuda="La que elegiste al generar los archivos, no la contraseña del portal del SAT."
        >
          {(control) => (
            <input
              {...control}
              {...form.register('contrasena')}
              type="password"
              // "off" no evita que el navegador ofrezca guardarla; "new-password" al menos no pone la de ZURQEN.
              autoComplete="new-password"
              required
              readOnly={isSubmitting}
            />
          )}
        </Campo>
        {error && (
          <p className="error" role="alert">
            {error}
          </p>
        )}
        {listo && (
          <p className="aviso" role="status">
            {guardado}
          </p>
        )}
        <div className="acciones">
          <button type="submit" className="boton" disabled={isSubmitting}>
            {isSubmitting ? 'Comprobando…' : `${enUso ? 'Reemplazar' : 'Guardar'} ${nombre}`}
          </button>
        </div>
      </form>
    </section>
  )
}

/** Configuración › CSD y e.firma (S2, PR 5; RF-NUC-07, RF-NUC-08). */
export default function Certificados() {
  const { data, error } = useQuery({
    queryKey: CONSULTA_DE_CERTIFICADOS,
    queryFn: ({ signal }) => obtenerCertificados(signal),
  })

  if (data) {
    return (
      <>
        <h1>CSD y e.firma</h1>
        <p className="subtitle">
          Se guardan cifrados en el servidor y no se pueden volver a descargar. Cada cambio queda en la bitácora.
        </p>
        <div className="empresa">
          {TARJETAS.map((t) => (
            <TarjetaDeCertificado key={t.tipo} tarjeta={t} enUso={data[t.clave]} />
          ))}
        </div>
      </>
    )
  }

  if (error) {
    return (
      <>
        <h1>CSD y e.firma</h1>
        <p className="error" role="alert">
          {mensajeDeError(error)}
        </p>
      </>
    )
  }

  return (
    <p className="cargando" role="status">
      Cargando CSD y e.firma…
    </p>
  )
}
