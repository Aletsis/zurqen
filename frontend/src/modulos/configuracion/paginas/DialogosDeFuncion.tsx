import { useMutation } from '@tanstack/react-query'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import { mensajeDeError } from '../../../compartido/api/errores.ts'
import Dialogo from '../../../compartido/componentes/Dialogo.tsx'
import Campo from '../../../compartido/formularios/Campo.tsx'
import { mostrarErrores } from '../../../compartido/formularios/errores.ts'
import {
  type MatrizDePermisos,
  type NuevaFuncion,
  crearFuncion,
  eliminarFuncion,
  renombrarFuncion,
} from '../api.ts'

type Funcion = MatrizDePermisos['funciones'][number]
type Valores = { nombre: string; plantilla: '' | NonNullable<NuevaFuncion['plantilla']> }

/** Alta (sin `funcion`) o cambio de nombre de una función propia (RF-NUC-03). */
export function FormularioDeFuncion(props: {
  funcion?: Funcion
  onGuardada: (matriz: MatrizDePermisos) => void
  onCancelar: () => void
}) {
  const { funcion, onGuardada, onCancelar } = props
  const titulo = funcion ? `Renombrar ${funcion.nombre}` : 'Agregar función'
  const [error, setError] = useState<string | null>(null)
  const form = useForm<Valores>({ defaultValues: { nombre: funcion?.nombre ?? '', plantilla: '' } })
  const { errors, isSubmitting } = form.formState

  const guardar = form.handleSubmit(async ({ nombre, plantilla }) => {
    setError(null)
    try {
      onGuardada(
        await (funcion ? renombrarFuncion(funcion.id, nombre) : crearFuncion({ nombre, plantilla: plantilla || null })),
      )
    } catch (e) {
      setError(mostrarErrores(e, ['nombre', 'plantilla'], form.setError))
    }
  })

  return (
    <Dialogo titulo={titulo} cerrable={!isSubmitting} onCerrar={onCancelar}>
      <form aria-label={titulo} onSubmit={(e) => void guardar(e)}>
        <Campo
          etiqueta="Nombre"
          error={errors.nombre?.message}
          ayuda={funcion ? 'Quienes tienen esta función la conservan.' : 'Por ejemplo, Almacén o Cobranza.'}
        >
          {(control) => (
            <input {...control} {...form.register('nombre')} required maxLength={60} readOnly={isSubmitting} />
          )}
        </Campo>
        {!funcion && (
          <Campo
            etiqueta="Empezar con los permisos de"
            error={errors.plantilla?.message}
            ayuda="Después de agregarla puedes marcar y desmarcar sus permisos."
          >
            {(control) => (
              <select {...control} {...form.register('plantilla')}>
                <option value="">Ninguno: los elijo yo</option>
                <option value="Ventas">Plantilla Ventas</option>
                <option value="Administracion">Plantilla Administración</option>
              </select>
            )}
          </Campo>
        )}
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
    </Dialogo>
  )
}

/** El servidor la niega si alguien la tiene, y dice cuántas personas son. */
export function ConfirmarEliminacion(props: {
  funcion: Funcion
  onEliminada: (matriz: MatrizDePermisos) => void
  onCancelar: () => void
}) {
  const { funcion, onEliminada, onCancelar } = props
  const eliminar = useMutation({ mutationFn: () => eliminarFuncion(funcion.id), onSuccess: onEliminada })
  return (
    <Dialogo titulo={`Eliminar ${funcion.nombre}`} cerrable={!eliminar.isPending} onCerrar={onCancelar}>
      <p>Se elimina con los permisos que le configuraste, y no se puede deshacer. Solo se puede si nadie la tiene.</p>
      {eliminar.error && (
        <p className="error" role="alert">
          {mensajeDeError(eliminar.error)}
        </p>
      )}
      <div className="acciones">
        <button
          type="button"
          className="boton peligro"
          disabled={eliminar.isPending}
          onClick={() => eliminar.mutate()}
        >
          Sí, eliminar
        </button>
        <button type="button" className="boton-secundario" disabled={eliminar.isPending} onClick={onCancelar}>
          Cancelar
        </button>
      </div>
    </Dialogo>
  )
}
