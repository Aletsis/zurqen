import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { mensajeDeError } from '../../../compartido/api/errores.ts'
import Dialogo from '../../../compartido/componentes/Dialogo.tsx'
import CamposDeDireccion from '../../../compartido/direcciones/CamposDeDireccion.tsx'
import {
  CAMPOS_DE_DIRECCION,
  type ValoresDeDireccion,
  lineaDeDireccion,
  valoresDeDireccion,
} from '../../../compartido/direcciones/direccion.ts'
import Campo from '../../../compartido/formularios/Campo.tsx'
import { mostrarErrores } from '../../../compartido/formularios/errores.ts'
import {
  type Cliente,
  type DireccionDeCliente,
  agregarDireccionDeCliente,
  desactivarDireccionDeCliente,
  editarDireccionDeCliente,
  listarDireccionesDeCliente,
  predeterminarDireccionDeCliente,
} from '../api.ts'

const CAMPOS_PROPIOS = ['nombre', 'referencias', 'recibe', 'telefono'] as const
const CAMPOS = [
  'nombre',
  ...CAMPOS_DE_DIRECCION.map((c) => `direccion.${c}` as const),
  'referencias',
  'recibe',
  'telefono',
  'paraEntrega',
] as const

type Valores = Record<(typeof CAMPOS_PROPIOS)[number], string> & {
  direccion: ValoresDeDireccion
  paraEntrega: boolean
  paraServicio: boolean
}

/** Para qué es: «Entregas», «Servicios» o «Entregas y servicios». */
const usos = (d: DireccionDeCliente) =>
  [d.paraEntrega && 'Entregas', d.paraServicio && (d.paraEntrega ? 'servicios' : 'Servicios')]
    .filter(Boolean)
    .join(' y ')

/** Alta (sin `direccion`) o edición de una dirección; los errores del servidor van en su campo. */
function FormularioDeDireccion(props: {
  cliente: Cliente
  direccion?: DireccionDeCliente
  onGuardada: (guardada: DireccionDeCliente) => void
  onCancelar: () => void
  /** Mientras se guarda, el diálogo no se cierra con Esc. */
  onGuardando: (guardando: boolean) => void
}) {
  const { cliente, direccion, onGuardada, onCancelar, onGuardando } = props
  const domicilioFiscal = cliente.datosFiscales?.domicilio
  const [error, setError] = useState<string | null>(null)
  const form = useForm<Valores>({
    defaultValues: {
      nombre: direccion?.nombre ?? '',
      direccion: valoresDeDireccion(direccion?.direccion),
      referencias: direccion?.referencias ?? '',
      recibe: direccion?.recibe ?? '',
      telefono: direccion?.telefono ?? '',
      paraEntrega: direccion?.paraEntrega ?? true,
      paraServicio: direccion?.paraServicio ?? false,
    },
  })
  const { errors, isSubmitting } = form.formState

  const guardar = form.handleSubmit(async (datos) => {
    setError(null)
    onGuardando(true)
    try {
      onGuardada(
        await (direccion
          ? editarDireccionDeCliente(cliente.id, direccion.id, datos)
          : agregarDireccionDeCliente(cliente.id, datos)),
      )
    } catch (e) {
      setError(mostrarErrores(e, CAMPOS, form.setError))
    } finally {
      onGuardando(false)
    }
  })

  return (
    <form aria-label={direccion ? `Editar ${direccion.nombre}` : 'Agregar dirección'} onSubmit={(e) => void guardar(e)}>
      <Campo
        etiqueta="Nombre"
        error={errors.nombre?.message}
        ayuda={'Para reconocerla, como "Bodega Apodaca" u "Oficina matriz".'}
      >
        {(control) => (
          <input {...control} {...form.register('nombre')} required maxLength={100} readOnly={isSubmitting} />
        )}
      </Campo>
      {domicilioFiscal && (
        <button
          type="button"
          className="boton-secundario"
          disabled={isSubmitting}
          onClick={() => form.setValue('direccion', valoresDeDireccion(domicilioFiscal))}
        >
          Usar el domicilio fiscal
        </button>
      )}
      <CamposDeDireccion form={form} prefijo="direccion" titulo="Dirección" deshabilitado={isSubmitting} />
      <Campo
        etiqueta="Referencias (opcional)"
        error={errors.referencias?.message}
        ayuda="Entre qué calles está, cómo es la fachada, el horario para recibir…"
      >
        {(control) => <input {...control} {...form.register('referencias')} maxLength={250} readOnly={isSubmitting} />}
      </Campo>
      <Campo etiqueta="Quién recibe (opcional)" error={errors.recibe?.message}>
        {(control) => <input {...control} {...form.register('recibe')} maxLength={200} readOnly={isSubmitting} />}
      </Campo>
      <Campo etiqueta="Teléfono de quien recibe (opcional)" error={errors.telefono?.message} ayuda="10 dígitos.">
        {(control) => (
          <input {...control} {...form.register('telefono')} inputMode="tel" maxLength={25} readOnly={isSubmitting} />
        )}
      </Campo>
      <fieldset className="direccion" aria-describedby={errors.paraEntrega ? 'error-de-usos' : undefined}>
        <legend>Para qué es</legend>
        <label className="permiso">
          <input type="checkbox" {...form.register('paraEntrega')} disabled={isSubmitting} />
          <span>Entregas</span>
        </label>
        <label className="permiso">
          <input type="checkbox" {...form.register('paraServicio')} disabled={isSubmitting} />
          <span>Servicios</span>
        </label>
        {errors.paraEntrega && (
          <small id="error-de-usos" className="error">
            {errors.paraEntrega.message}
          </small>
        )}
      </fieldset>
      {error && (
        <p className="error" role="alert">
          {error}
        </p>
      )}
      <div className="acciones">
        <button type="submit" className="boton" disabled={isSubmitting}>
          {isSubmitting ? 'Guardando…' : 'Guardar'}
        </button>
        <button type="button" className="boton-secundario" disabled={isSubmitting} onClick={onCancelar}>
          Cancelar
        </button>
      </div>
    </form>
  )
}

type Vista =
  | { tipo: 'lista' }
  | { tipo: 'formulario'; direccion?: DireccionDeCliente }
  | { tipo: 'baja'; direccion: DireccionDeCliente }

/**
 * RF-COM-07 (S2): los lugares donde se le entrega o se le presta un servicio a un cliente, que pueden no ser su domicilio
 * fiscal. Todos los ven; solo AdministrarClientes permite agregarlos, cambiarlos y darlos de baja.
 */
export default function DireccionesDeCliente(props: { cliente: Cliente; administra: boolean; onCerrar: () => void }) {
  const { cliente, administra, onCerrar } = props
  const consultas = useQueryClient()
  const consulta = ['clientes', cliente.id, 'direcciones']
  const [vista, setVista] = useState<Vista>({ tipo: 'lista' })
  const [aviso, setAviso] = useState<string | null>(null)
  const [guardando, setGuardando] = useState(false)
  const { data, error } = useQuery({
    queryKey: consulta,
    queryFn: ({ signal }) => listarDireccionesDeCliente(cliente.id, signal),
  })

  const volverCon = (mensaje: string) => {
    setVista({ tipo: 'lista' })
    setAviso(mensaje)
    void consultas.invalidateQueries({ queryKey: consulta })
  }
  const ir = (nueva: Vista) => {
    setAviso(null)
    predeterminar.reset()
    setVista(nueva)
  }
  const predeterminar = useMutation({
    mutationFn: (d: DireccionDeCliente) => predeterminarDireccionDeCliente(cliente.id, d.id),
    onSuccess: (_, d) => volverCon(`${d.nombre} es ahora la predeterminada.`),
  })
  const baja = useMutation({
    mutationFn: (d: DireccionDeCliente) => desactivarDireccionDeCliente(cliente.id, d.id),
    onSuccess: (_, d) => volverCon(`${d.nombre} quedó dada de baja.`),
  })

  const titulo =
    vista.tipo === 'formulario'
      ? vista.direccion
        ? `Editar ${vista.direccion.nombre}`
        : 'Agregar dirección'
      : vista.tipo === 'baja'
        ? `Dar de baja ${vista.direccion.nombre}`
        : `Direcciones de ${cliente.nombre}`

  return (
    <Dialogo titulo={titulo} cerrable={!guardando && !baja.isPending && !predeterminar.isPending} onCerrar={onCerrar}>
      {vista.tipo === 'formulario' && (
        <FormularioDeDireccion
          cliente={cliente}
          direccion={vista.direccion}
          onCancelar={() => ir({ tipo: 'lista' })}
          onGuardando={setGuardando}
          onGuardada={(d) => volverCon(vista.direccion ? `Datos de ${d.nombre} guardados.` : `${d.nombre} quedó agregada.`)}
        />
      )}
      {vista.tipo === 'baja' && (
        <>
          <p>
            Dejará de proponerse al cotizar y al pedir. Los documentos que ya la usaron la conservan.
            {vista.direccion.predeterminada && ' La más antigua de las demás pasará a ser la predeterminada.'}
          </p>
          {baja.error && (
            <p className="error" role="alert">
              {mensajeDeError(baja.error)}
            </p>
          )}
          <div className="acciones">
            <button
              type="button"
              className="boton peligro"
              disabled={baja.isPending}
              onClick={() => baja.mutate(vista.direccion)}
            >
              Sí, dar de baja
            </button>
            <button
              type="button"
              className="boton-secundario"
              disabled={baja.isPending}
              onClick={() => {
                baja.reset()
                ir({ tipo: 'lista' })
              }}
            >
              Cancelar
            </button>
          </div>
        </>
      )}
      {vista.tipo === 'lista' && (
        <>
          <p className="subtitle">
            Dónde se le entrega o se le presta un servicio; pueden no ser su domicilio fiscal. La predeterminada es la que se
            propone al cotizar y al pedir.
          </p>
          {aviso && (
            <p className="aviso" role="status">
              {aviso}
            </p>
          )}
          {(error ?? predeterminar.error) && (
            <p className="error" role="alert">
              {mensajeDeError(error ?? predeterminar.error)}
            </p>
          )}
          {!data && !error && (
            <p className="cargando" role="status">
              Cargando direcciones…
            </p>
          )}
          {data?.length === 0 && <p>Todavía no tiene direcciones de entrega o servicio.</p>}
          {data && data.length > 0 && (
            <ul className="direcciones">
              {data.map((d) => (
                <li key={d.id} aria-label={d.nombre}>
                  <strong>{d.nombre}</strong>
                  {d.predeterminada && <span className="etiqueta">Predeterminada</span>}
                  <span>{lineaDeDireccion(d.direccion)}</span>
                  <small className="ayuda">
                    {[usos(d), d.referencias, d.recibe && `Recibe ${d.recibe}`, d.telefono].filter(Boolean).join(' · ')}
                  </small>
                  {administra && (
                    <div className="acciones">
                      <button
                        type="button"
                        className="boton-secundario"
                        aria-label={`Editar ${d.nombre}`}
                        onClick={() => ir({ tipo: 'formulario', direccion: d })}
                      >
                        Editar
                      </button>
                      {!d.predeterminada && (
                        <button
                          type="button"
                          className="boton-secundario"
                          aria-label={`Hacer predeterminada ${d.nombre}`}
                          disabled={predeterminar.isPending}
                          onClick={() => predeterminar.mutate(d)}
                        >
                          Hacer predeterminada
                        </button>
                      )}
                      <button
                        type="button"
                        className="boton-secundario"
                        aria-label={`Dar de baja ${d.nombre}`}
                        onClick={() => ir({ tipo: 'baja', direccion: d })}
                      >
                        Dar de baja
                      </button>
                    </div>
                  )}
                </li>
              ))}
            </ul>
          )}
          <div className="acciones">
            {administra && (
              <button type="button" className="boton" onClick={() => ir({ tipo: 'formulario' })}>
                Agregar dirección
              </button>
            )}
            <button type="button" className="boton-secundario" onClick={onCerrar}>
              Cerrar
            </button>
          </div>
        </>
      )}
    </Dialogo>
  )
}
