import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { mensajeDeError } from '../../../compartido/api/errores.ts'
import Campo from '../../../compartido/formularios/Campo.tsx'
import { mostrarErrores } from '../../../compartido/formularios/errores.ts'
import { type TextosDelPdf, guardarTextosDelPdf, obtenerTextosDelPdf } from '../api.ts'

const CONSULTA = ['textos-del-pdf']

const TEXTOS = [
  { clave: 'deContado', nombre: 'Texto de las facturas de contado', ejemplo: 'Por ejemplo, tu política de devoluciones.' },
  { clave: 'deCredito', nombre: 'Texto de las facturas a crédito', ejemplo: 'Por ejemplo, el plazo y la cuenta para depositar.' },
  { clave: 'fijo', nombre: 'Texto de todas las facturas', ejemplo: 'Va al final. Por ejemplo, tu horario y tu teléfono.' },
] as const
const CAMPOS = ['deContado.texto', 'deCredito.texto', 'fijo.texto'] as const

function Formulario({ textos, onGuardados }: { textos: TextosDelPdf; onGuardados: (textos: TextosDelPdf) => void }) {
  const [resultado, setResultado] = useState<{ texto: string; mal: boolean } | null>(null)
  const { register, handleSubmit, setError, formState } = useForm<TextosDelPdf>({ values: textos })
  const { errors, isSubmitting } = formState

  const guardar = handleSubmit(async (valores) => {
    setResultado(null)
    try {
      onGuardados(await guardarTextosDelPdf(valores))
      setResultado({ texto: 'Textos guardados.', mal: false })
    } catch (e) {
      const texto = mostrarErrores(e, CAMPOS, setError)
      setResultado(texto === null ? null : { texto, mal: true })
    }
  })

  return (
    <form className="formulario" aria-label="Textos del PDF" onSubmit={(e) => void guardar(e)}>
      <label className="permiso">
        <input type="checkbox" {...register('mostrarObservaciones')} disabled={isSubmitting} />
        <span>Mostrar las observaciones de cada factura</span>
      </label>
      {TEXTOS.map(({ clave, nombre, ejemplo }) => (
        <div key={clave}>
          <Campo etiqueta={nombre} ayuda={ejemplo} error={errors[clave]?.texto?.message}>
            {(c) => (
              <textarea {...c} {...register(`${clave}.texto`)} rows={3} maxLength={2000} readOnly={isSubmitting} />
            )}
          </Campo>
          <label className="permiso">
            <input
              type="checkbox"
              aria-label={`Mostrar: ${nombre}`}
              {...register(`${clave}.mostrar`)}
              disabled={isSubmitting}
            />
            <span>Mostrarlo en el PDF</span>
          </label>
        </div>
      ))}
      {resultado && (
        <p className={resultado.mal ? 'error' : 'aviso'} role={resultado.mal ? 'alert' : 'status'}>
          {resultado.texto}
        </p>
      )}
      <div className="acciones">
        <button type="submit" className="boton" disabled={isSubmitting}>
          {isSubmitting ? 'Guardando…' : 'Guardar textos'}
        </button>
      </div>
    </form>
  )
}

/** Configuración › Textos del PDF (RF-FAC-13): es de Facturación, como el PAC. */
export default function ConfiguracionDeTextos() {
  const consultas = useQueryClient()
  const { data, error } = useQuery({ queryKey: CONSULTA, queryFn: ({ signal }) => obtenerTextosDelPdf(signal) })

  return (
    <>
      <h1>Textos del PDF</h1>
      <p className="subtitle">Qué dicen los PDF de tus facturas además de lo que exige el SAT.</p>
      {error && (
        <p className="error" role="alert">
          {mensajeDeError(error)}
        </p>
      )}
      {data ? (
        <section className="card">
          <Formulario textos={data} onGuardados={(textos) => consultas.setQueryData<TextosDelPdf>(CONSULTA, textos)} />
          <p className="nota">
            Vale para las facturas que se timbren desde ahora: las anteriores conservan los textos que tenían. No van en el XML.
            Cada cambio queda en la bitácora.
          </p>
        </section>
      ) : (
        !error && (
          <p className="cargando" role="status">
            Cargando los textos…
          </p>
        )
      )}
    </>
  )
}
