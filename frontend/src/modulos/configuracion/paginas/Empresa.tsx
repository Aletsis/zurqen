import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useState } from 'react'
import { Controller, useForm, useWatch } from 'react-hook-form'
import { ApiError, mensajeDeError } from '../../../compartido/api/errores.ts'
import SelectorDeCatalogo from '../../../compartido/catalogos/SelectorDeCatalogo.tsx'
import { buscarClaveSat } from '../../../compartido/catalogos/api.ts'
import Campo from '../../../compartido/formularios/Campo.tsx'
import { mostrarErrores } from '../../../compartido/formularios/errores.ts'
import { useSesion } from '../../../compartido/sesion/contexto.ts'
import {
  type DatosFiscales,
  type Empresa as DatosDeEmpresa,
  cambiarDatosFiscales,
  cambiarLogotipo,
  cambiarNumeroDeEmpleadoObligatorio,
  obtenerEmpresa,
  urlDelLogotipo,
} from '../api.ts'
import { problemaDelLogotipo, tieneRegimenDeCapital, tipoDePersona } from '../empresa.ts'

const CONSULTA = ['empresa']

const datosDe = ({ rfc, razonSocial, regimenFiscal, codigoPostal }: DatosDeEmpresa): DatosFiscales => ({
  rfc,
  razonSocial,
  regimenFiscal,
  codigoPostal,
})

/** El estado del código postal, para confirmar que es el correcto; el servidor lo valida al guardar. */
function useEstadoDelCodigoPostal(codigoPostal: string): string | undefined {
  const { data } = useQuery({
    queryKey: ['catalogo', 'CodigoPostal', codigoPostal],
    queryFn: ({ signal }) => buscarClaveSat('CodigoPostal', codigoPostal, signal),
    enabled: /^\d{5}$/.test(codigoPostal),
    staleTime: Infinity,
  })
  if (data === undefined) return undefined
  return data?.descripcion ?? 'No está vigente en el catálogo del SAT.'
}

/** RF-NUC-06: los datos como están en la constancia de situación fiscal. */
function DatosFiscalesDeLaEmpresa({ empresa }: { empresa: DatosDeEmpresa }) {
  const { recargar } = useSesion()
  const consultas = useQueryClient()
  const [error, setError] = useState<string | null>(null)
  const [guardado, setGuardado] = useState(false)
  const form = useForm<DatosFiscales>({ defaultValues: datosDe(empresa) })
  const { errors, isDirty, isSubmitting } = form.formState
  const [rfc, razonSocial, codigoPostal] = useWatch({
    control: form.control,
    name: ['rfc', 'razonSocial', 'codigoPostal'],
  })
  const persona = tipoDePersona(rfc)
  const estado = useEstadoDelCodigoPostal(codigoPostal.trim())

  const guardar = form.handleSubmit(async (datos) => {
    setError(null)
    setGuardado(false)
    try {
      const guardada = await cambiarDatosFiscales(datos)
      consultas.setQueryData(CONSULTA, guardada)
      form.reset(datosDe(guardada))
      setGuardado(true)
    } catch (e) {
      setError(mostrarErrores(e, ['rfc', 'razonSocial', 'regimenFiscal', 'codigoPostal'], form.setError))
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
        <Campo etiqueta="Código postal del domicilio fiscal" error={errors.codigoPostal?.message} ayuda={estado}>
          {(control) => (
            <input
              {...control}
              {...form.register('codigoPostal')}
              required
              inputMode="numeric"
              maxLength={5}
              readOnly={isSubmitting}
            />
          )}
        </Campo>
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
        <img className="logotipo" src={elegido.url} alt="Vista previa del logotipo nuevo" />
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

/** RF-NUC-11: al cambiarlo se recarga la sesión, que es de donde las pantallas leen el ajuste. */
function NumeroDeEmpleadoObligatorio() {
  const { estado, recargar } = useSesion()
  const obligatorio = estado.tipo === 'con-sesion' && estado.sesion.empresa.numeroDeEmpleadoObligatorio
  const cambiar = useMutation({
    mutationFn: async (valor: boolean) => {
      await cambiarNumeroDeEmpleadoObligatorio(valor)
      await recargar()
    },
  })

  return (
    <section className="card" aria-labelledby="titulo-ajuste-numero">
      <h2 id="titulo-ajuste-numero">Número de empleado</h2>
      <label className="permiso">
        <input
          type="checkbox"
          checked={obligatorio}
          disabled={cambiar.isPending}
          aria-describedby="ayuda-ajuste-numero"
          onChange={(e) => cambiar.mutate(e.target.checked)}
        />
        <span>El número de empleado es obligatorio</span>
      </label>
      <small id="ayuda-ajuste-numero" className="ayuda">
        Se pide al dar de alta y al editar a una persona. Quien aún no lo tiene puede seguir entrando.
      </small>
      {cambiar.error && (
        <p className="error" role="alert">
          {mensajeDeError(cambiar.error)}
        </p>
      )}
    </section>
  )
}

/** Configuración › Empresa (S2, PR 3): datos fiscales, logotipo y ajustes de la empresa activa. */
export default function Empresa() {
  const { data: empresa, error } = useQuery({
    queryKey: CONSULTA,
    queryFn: ({ signal }) => obtenerEmpresa(signal),
  })

  if (empresa) {
    return (
      <>
        <h1>Empresa</h1>
        <p className="subtitle">Con estos datos se emiten las facturas. Cada cambio queda en la bitácora.</p>
        <div className="empresa">
          <DatosFiscalesDeLaEmpresa empresa={empresa} />
          <LogotipoDeLaEmpresa empresa={empresa} />
          <NumeroDeEmpleadoObligatorio />
        </div>
      </>
    )
  }

  if (error) {
    return (
      <>
        <h1>Empresa</h1>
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
