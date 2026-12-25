import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { Controller, useForm, useWatch } from 'react-hook-form'
import { ApiError, mensajeDeError } from '../../../compartido/api/errores.ts'
import SelectorDeCatalogo from '../../../compartido/catalogos/SelectorDeCatalogo.tsx'
import CamposDeDireccion from '../../../compartido/direcciones/CamposDeDireccion.tsx'
import {
  CAMPOS_DE_DIRECCION,
  type ValoresDeDireccion,
  valoresDeDireccion,
} from '../../../compartido/direcciones/direccion.ts'
import { RESICO, tieneRegimenDeCapital, tipoDePersona } from '../../../compartido/fiscal/rfc.ts'
import Campo from '../../../compartido/formularios/Campo.tsx'
import { mostrarErrores } from '../../../compartido/formularios/errores.ts'
import { useSesion } from '../../../compartido/sesion/contexto.ts'
import {
  type Empresa as DatosDeEmpresa,
  type EstimuloFronterizo,
  cambiarDatosFiscales,
  cambiarLogotipo,
  obtenerEmpresa,
  urlDelLogotipo,
} from '../api.ts'
import { NO_ES_IMAGEN, problemaDelLogotipo } from '../empresa.ts'

const CONSULTA = ['empresa']

/** RF-FIS-05 */
const ESTIMULOS: Record<EstimuloFronterizo, string> = {
  Ninguno: 'No tiene',
  Norte: 'Frontera norte',
  Sur: 'Frontera sur',
  Ambos: 'Frontera norte y sur',
}

const CAMPOS_PROPIOS = ['rfc', 'razonSocial', 'regimenFiscal'] as const
const CAMPOS = [...CAMPOS_PROPIOS, ...CAMPOS_DE_DIRECCION.map((c) => `domicilio.${c}` as const)]

type Valores = Record<(typeof CAMPOS_PROPIOS)[number], string> & {
  domicilio: ValoresDeDireccion
  sinRetencionDeIsr: boolean
  estimuloFronterizo: EstimuloFronterizo
}

const datosDe = ({
  rfc,
  razonSocial,
  regimenFiscal,
  codigoPostal,
  domicilio,
  sinRetencionDeIsr,
  estimuloFronterizo,
}: DatosDeEmpresa): Valores => ({
  rfc,
  razonSocial,
  regimenFiscal,
  sinRetencionDeIsr,
  estimuloFronterizo,
  // Sin el domicilio completo, la empresa solo tiene su código postal.
  domicilio: { ...valoresDeDireccion(domicilio), codigoPostal },
})

/** RF-NUC-06: los datos como están en la constancia de situación fiscal. */
function DatosFiscalesDeLaEmpresa({ empresa }: { empresa: DatosDeEmpresa }) {
  const { recargar } = useSesion()
  const consultas = useQueryClient()
  const [error, setError] = useState<string | null>(null)
  const [guardado, setGuardado] = useState(false)
  const form = useForm<Valores>({ defaultValues: datosDe(empresa) })
  const { errors, isDirty, isSubmitting } = form.formState
  const [rfc, razonSocial, regimen] = useWatch({ control: form.control, name: ['rfc', 'razonSocial', 'regimenFiscal'] })
  const persona = tipoDePersona(rfc)
  // A los demás no se les retiene ISR al facturar (RF-FIS-03).
  const enResico = persona === 'fisica' && regimen === RESICO

  const guardar = form.handleSubmit(async (datos) => {
    setError(null)
    setGuardado(false)
    try {
      const guardada = await cambiarDatosFiscales({
        ...datos,
        sinRetencionDeIsr: enResico && datos.sinRetencionDeIsr,
      })
      consultas.setQueryData(CONSULTA, guardada)
      form.reset(datosDe(guardada))
      setGuardado(true)
    } catch (e) {
      setError(mostrarErrores(e, CAMPOS, form.setError))
      return
    }
    // La sesión lleva el nombre de la empresa. Si no se puede releer, los datos ya quedaron: se verá al cambiar de página.
    await recargar().catch(() => {})
  })

  return (
    <section className="card" aria-labelledby="titulo-datos-fiscales">
      <h2 id="titulo-datos-fiscales">Datos fiscales</h2>
      <form className="formulario" aria-labelledby="titulo-datos-fiscales" onSubmit={(e) => void guardar(e)}>
        <Campo
          etiqueta="RFC"
          error={errors.rfc?.message}
          ayuda={persona && (persona === 'moral' ? 'Persona moral' : 'Persona física')}
        >
          {(control) => (
            <input
              {...control}
              {...form.register('rfc')}
              required
              maxLength={13}
              autoCapitalize="characters"
              spellCheck={false}
              readOnly={isSubmitting}
            />
          )}
        </Campo>
        <Campo
          etiqueta="Nombre o razón social"
          error={errors.razonSocial?.message}
          ayuda={
            tieneRegimenDeCapital(razonSocial)
              ? 'Revisa tu constancia: en el CFDI 4.0 el nombre va sin el tipo de sociedad, como "S.A. de C.V."'
              : 'Exactamente como aparece en la constancia de situación fiscal.'
          }
        >
          {(control) => (
            <input {...control} {...form.register('razonSocial')} required maxLength={300} readOnly={isSubmitting} />
          )}
        </Campo>
        <Controller
          control={form.control}
          name="regimenFiscal"
          render={({ field }) => (
            <SelectorDeCatalogo
              catalogo="RegimenFiscal"
              etiqueta="Régimen fiscal"
              valor={field.value}
              aplica={(c) => persona === null || c.atributos[persona] === 'true'}
              error={errors.regimenFiscal?.message}
              ref={field.ref}
              onCambio={field.onChange}
            />
          )}
        />
        {enResico && (
          <div>
            <label className="permiso">
              <input
                type="checkbox"
                {...form.register('sinRetencionDeIsr')}
                disabled={isSubmitting}
                aria-describedby="ayuda-sin-retencion"
              />
              <span>El SAT no obliga a que me retengan ISR</span>
            </label>
            <small id="ayuda-sin-retencion" className="ayuda">
              Márcalo solo si el SAT te lo confirmó. Si no, las facturas a personas morales proponen la retención de 1.25 %.
            </small>
          </div>
        )}
        <Campo
          etiqueta="Estímulo de IVA en la frontera"
          ayuda="Hace falta para facturar con IVA de 8 %. Elígelo solo si el SAT se lo reconoce a la empresa."
        >
          {(control) => (
            <select {...control} {...form.register('estimuloFronterizo')} disabled={isSubmitting}>
              {Object.entries(ESTIMULOS).map(([valor, nombre]) => (
                <option key={valor} value={valor}>
                  {nombre}
                </option>
              ))}
            </select>
          )}
        </Campo>
        <CamposDeDireccion
          form={form}
          prefijo="domicilio"
          titulo="Domicilio fiscal"
          deshabilitado={isSubmitting}
          ayuda={empresa.domicilio ? undefined : 'Falta completarlo: cópialo de tu constancia de situación fiscal.'}
        />
        {error && (
          <p className="error" role="alert">
            {error}
          </p>
        )}
        {guardado && !isDirty && (
          <p className="aviso" role="status">
            Datos fiscales guardados.
          </p>
        )}
        <div className="acciones">
          <button type="submit" className="boton" disabled={isSubmitting}>
            {isSubmitting ? 'Guardando…' : 'Guardar datos fiscales'}
          </button>
        </div>
      </form>
    </section>
  )
}

/** El motivo que da el servidor para el archivo, o el mensaje general. */
const errorDelArchivo = (e: Error) => (e instanceof ApiError && e.errores.archivo?.join(' ')) || mensajeDeError(e)

/** RF-NUC-10: se elige la imagen, se ve antes de guardarla y reemplaza a la anterior. */
function LogotipoDeLaEmpresa({ empresa }: { empresa: DatosDeEmpresa }) {
  const consultas = useQueryClient()
  const [elegido, setElegido] = useState<{ archivo: File; url: string } | null>(null)
  const [problema, setProblema] = useState<string | null>(null)
  const subir = useMutation({
    mutationFn: cambiarLogotipo,
    onSuccess: (guardada) => {
      consultas.setQueryData(CONSULTA, guardada)
      setElegido(null)
    },
  })
  const url = elegido?.url

  useEffect(() => {
    if (url) return () => URL.revokeObjectURL(url)
  }, [url])

  function elegir(archivo: File | undefined) {
    if (!archivo) return
    const motivo = problemaDelLogotipo(archivo)
    subir.reset()
    setProblema(motivo)
    setElegido(motivo ? null : { archivo, url: URL.createObjectURL(archivo) })
  }

  const error = problema ?? (subir.error && errorDelArchivo(subir.error))

  return (
    <section className="card" aria-labelledby="titulo-logotipo">
      <h2 id="titulo-logotipo">Logotipo</h2>
      {elegido ? (
        <img
          className="logotipo"
          src={elegido.url}
          alt="Vista previa del logotipo nuevo"
          onError={() => {
            // Se llama como imagen, pero su contenido no lo es; el servidor lo rechazaría igual.
            setProblema(NO_ES_IMAGEN)
            setElegido(null)
          }}
        />
      ) : empresa.logotipo ? (
        <img className="logotipo" src={urlDelLogotipo(empresa.logotipo.version)} alt="Logotipo de la empresa" />
      ) : (
        <p className="nota">La empresa todavía no tiene logotipo.</p>
      )}
      <Campo
        etiqueta={empresa.logotipo ? 'Cambiar logotipo' : 'Elegir logotipo'}
        error={error ?? undefined}
        ayuda="PNG o JPEG de hasta 1 MB. Aparecerá en cotizaciones y facturas."
      >
        {(control) => (
          <input
            {...control}
            type="file"
            accept="image/png,image/jpeg"
            disabled={subir.isPending}
            onChange={(e) => {
              elegir(e.target.files?.[0])
              // Para poder elegir otra vez el mismo archivo después de cancelar.
              e.target.value = ''
            }}
          />
        )}
      </Campo>
      {elegido && (
        <div className="acciones">
          <button
            type="button"
            className="boton"
            disabled={subir.isPending}
            onClick={() => subir.mutate(elegido.archivo)}
          >
            {subir.isPending ? 'Guardando…' : 'Guardar logotipo'}
          </button>
          <button
            type="button"
            className="boton-secundario"
            disabled={subir.isPending}
            onClick={() => {
              subir.reset()
              setElegido(null)
            }}
          >
            Cancelar
          </button>
        </div>
      )}
      {subir.isSuccess && (
        <p className="aviso" role="status">
          Logotipo guardado.
        </p>
      )}
    </section>
  )
}

/** Configuración › Datos fiscales y logotipo de la empresa activa (S2, PR 3). */
export default function Empresa() {
  const { data: empresa, error } = useQuery({
    queryKey: CONSULTA,
    queryFn: ({ signal }) => obtenerEmpresa(signal),
  })

  if (empresa) {
    return (
      <>
        <h1>Datos fiscales y logotipo</h1>
        <p className="subtitle">Con estos datos se emiten las facturas. Cada cambio queda en la bitácora.</p>
        <div className="empresa">
          <DatosFiscalesDeLaEmpresa empresa={empresa} />
          <LogotipoDeLaEmpresa empresa={empresa} />
        </div>
      </>
    )
  }

  if (error) {
    return (
      <>
        <h1>Datos fiscales y logotipo</h1>
        <p className="error" role="alert">
          {mensajeDeError(error)}
        </p>
      </>
    )
  }

  return (
    <p className="cargando" role="status">
      Cargando datos de la empresa…
    </p>
  )
}
