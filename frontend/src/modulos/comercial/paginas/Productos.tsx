import { keepPreviousData, useInfiniteQuery, useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Controller, useForm, useWatch } from 'react-hook-form'
import { mensajeDeError } from '../../../compartido/api/errores.ts'
import BuscadorDeCatalogo from '../../../compartido/catalogos/BuscadorDeCatalogo.tsx'
import SelectorDeCatalogo from '../../../compartido/catalogos/SelectorDeCatalogo.tsx'
import Dialogo from '../../../compartido/componentes/Dialogo.tsx'
import TablaConCursor, { type Columna } from '../../../compartido/componentes/TablaConCursor.tsx'
import Campo from '../../../compartido/formularios/Campo.tsx'
import { mostrarErrores } from '../../../compartido/formularios/errores.ts'
import { useRetrasado } from '../../../compartido/formularios/useRetrasado.ts'
import { conComas, enPesos } from '../../../compartido/montos/monto.ts'
import { useSesion } from '../../../compartido/sesion/contexto.ts'
import { type Permiso, tieneAlguno } from '../../../compartido/sesion/permisos.ts'
import {
  type IvaPorDefecto,
  type Producto,
  type RetencionDeIva,
  cambiarPrecio,
  crearProducto,
  desactivarProducto,
  editarProducto,
  listarProductos,
} from '../api.ts'

const CONSULTA = 'productos'

const CAMPOS = [
  'descripcion',
  'numeroIdentificacion',
  'claveProdServ',
  'claveUnidad',
  'precioUnitario',
  'objetoImp',
  'iva',
  'retencionDeIva',
] as const

type Valores = Record<Exclude<(typeof CAMPOS)[number], 'iva' | 'retencionDeIva'>, string> & {
  iva: IvaPorDefecto
  retencionDeIva: RetencionDeIva
}

/** "Sí objeto de impuesto": el único que lleva IVA. */
const CON_IMPUESTOS = '02'
/** Los demás son de casos especiales de IVA e IEPS: el servidor todavía no los admite. */
const OBJETOS_ADMITIDOS = ['01', CON_IMPUESTOS, '03', '04']

const IVAS: Readonly<Record<IvaPorDefecto, string>> = {
  Tasa16: '16 %',
  Tasa8: '8 % (región fronteriza)',
  Tasa0: '0 %',
  Exento: 'Exento',
}

/** Sin IVA que trasladar no hay qué retener. */
const CON_RETENCION: readonly IvaPorDefecto[] = ['Tasa16', 'Tasa8']

const RETENCIONES: Readonly<Record<RetencionDeIva, string>> = {
  Ninguna: 'Ninguna',
  DosTercerasPartes: 'Dos terceras partes (servicio personal, comisión o renta)',
  Autotransporte: '4 % (autotransporte de bienes)',
}

/**
 * Alta (sin `producto`) o edición de un producto o servicio; los errores del servidor van en su campo. Al editar no se
 * cambia el precio: tiene su propio permiso y su propio diálogo.
 */
function FormularioDeProducto(props: {
  producto?: Producto
  onGuardado: (guardado: Producto) => void
  onCancelar: () => void
}) {
  const { producto, onGuardado, onCancelar } = props
  const titulo = producto ? `Editar ${producto.descripcion}` : 'Agregar producto o servicio'
  const [error, setError] = useState<string | null>(null)
  const form = useForm<Valores>({
    defaultValues: {
      descripcion: producto?.descripcion ?? '',
      numeroIdentificacion: producto?.numeroIdentificacion ?? '',
      claveProdServ: producto?.claveProdServ ?? '',
      claveUnidad: producto?.claveUnidad ?? '',
      precioUnitario: '',
      objetoImp: producto?.objetoImp ?? CON_IMPUESTOS,
      iva: producto?.iva ?? 'Tasa16',
      retencionDeIva: producto?.retencionDeIva ?? 'Ninguna',
    },
  })
  const { errors, isSubmitting } = form.formState
  const [objetoImp, iva] = useWatch({ control: form.control, name: ['objetoImp', 'iva'] })
  const conIva = objetoImp === CON_IMPUESTOS
  const conRetencion = conIva && CON_RETENCION.includes(iva)

  const guardar = form.handleSubmit(async (valores) => {
    const { precioUnitario, ...resto } = valores
    const datos = {
      ...resto,
      iva: conIva ? valores.iva : null,
      retencionDeIva: conRetencion ? valores.retencionDeIva : 'Ninguna',
    }
    setError(null)
    try {
      onGuardado(await (producto ? editarProducto(producto.id, datos) : crearProducto({ ...datos, precioUnitario })))
    } catch (e) {
      setError(mostrarErrores(e, CAMPOS, form.setError))
    }
  })

  return (
    <Dialogo titulo={titulo} cerrable={!isSubmitting} onCerrar={onCancelar}>
      <form aria-label={titulo} onSubmit={(e) => void guardar(e)}>
        <Campo
          etiqueta="Descripción"
          error={errors.descripcion?.message}
          ayuda="Así aparecerá en las cotizaciones y facturas."
        >
          {(control) => (
            <input {...control} {...form.register('descripcion')} required maxLength={1000} readOnly={isSubmitting} />
          )}
        </Campo>
        <Campo
          etiqueta="Número de identificación (opcional)"
          error={errors.numeroIdentificacion?.message}
          ayuda="El código o número de parte con que lo manejan en la empresa."
        >
          {(control) => (
            <input
              {...control}
              {...form.register('numeroIdentificacion')}
              maxLength={100}
              spellCheck={false}
              readOnly={isSubmitting}
            />
          )}
        </Campo>
        <Controller
          control={form.control}
          name="claveProdServ"
          render={({ field }) => (
            <BuscadorDeCatalogo
              catalogo="ClaveProdServ"
              etiqueta="Clave del SAT"
              ayuda="Busca por nombre o por clave. Si ninguna corresponde, usa 01010101."
              valor={field.value}
              error={errors.claveProdServ?.message}
              deshabilitado={isSubmitting}
              ref={field.ref}
              onCambio={field.onChange}
            />
          )}
        />
        <Controller
          control={form.control}
          name="claveUnidad"
          render={({ field }) => (
            <BuscadorDeCatalogo
              catalogo="ClaveUnidad"
              etiqueta="Unidad"
              ayuda="Por ejemplo, pieza (H87) o unidad de servicio (E48)."
              valor={field.value}
              error={errors.claveUnidad?.message}
              deshabilitado={isSubmitting}
              ref={field.ref}
              onCambio={field.onChange}
            />
          )}
        />
        {!producto && (
          <Campo
            etiqueta="Precio unitario"
            error={errors.precioUnitario?.message}
            ayuda="En pesos, antes de impuestos. Puedes cambiarlo en cada cotización."
          >
            {(control) => (
              <input
                {...control}
                {...form.register('precioUnitario')}
                required
                inputMode="decimal"
                maxLength={25}
                autoComplete="off"
                readOnly={isSubmitting}
              />
            )}
          </Campo>
        )}
        <Controller
          control={form.control}
          name="objetoImp"
          render={({ field }) => (
            <SelectorDeCatalogo
              catalogo="ObjetoImp"
              etiqueta="Objeto de impuesto"
              valor={field.value}
              aplica={(c) => OBJETOS_ADMITIDOS.includes(c.clave)}
              error={errors.objetoImp?.message}
              ref={field.ref}
              onCambio={field.onChange}
            />
          )}
        />
        {conIva && (
          <Campo etiqueta="IVA" error={errors.iva?.message}>
            {(control) => (
              <select {...control} {...form.register('iva')}>
                {Object.entries(IVAS).map(([valor, nombre]) => (
                  <option key={valor} value={valor}>
                    {nombre}
                  </option>
                ))}
              </select>
            )}
          </Campo>
        )}
        {conRetencion && (
          <Campo
            etiqueta="Retención de IVA"
            error={errors.retencionDeIva?.message}
            ayuda="La que te hace un cliente que es persona moral. En productos y servicios empresariales no hay."
          >
            {(control) => (
              <select {...control} {...form.register('retencionDeIva')}>
                {Object.entries(RETENCIONES).map(([valor, nombre]) => (
                  <option key={valor} value={valor}>
                    {nombre}
                  </option>
                ))}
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

function FormularioDePrecio(props: {
  producto: Producto
  onGuardado: (guardado: Producto) => void
  onCancelar: () => void
}) {
  const { producto, onGuardado, onCancelar } = props
  const titulo = `Cambiar el precio de ${producto.descripcion}`
  const [error, setError] = useState<string | null>(null)
  const form = useForm({ defaultValues: { precioUnitario: conComas(producto.precioUnitario) } })
  const { errors, isSubmitting } = form.formState

  const guardar = form.handleSubmit(async ({ precioUnitario }) => {
    setError(null)
    try {
      onGuardado(await cambiarPrecio(producto.id, precioUnitario))
    } catch (e) {
      setError(mostrarErrores(e, ['precioUnitario'], form.setError))
    }
  })

  return (
    <Dialogo titulo={titulo} cerrable={!isSubmitting} onCerrar={onCancelar}>
      <form aria-label={titulo} onSubmit={(e) => void guardar(e)}>
        <Campo
          etiqueta="Precio unitario"
          error={errors.precioUnitario?.message}
          ayuda="En pesos, antes de impuestos. Los documentos en que ya lo usaste no cambian."
        >
          {(control) => (
            <input
              {...control}
              {...form.register('precioUnitario')}
              required
              inputMode="decimal"
              maxLength={25}
              autoComplete="off"
              readOnly={isSubmitting}
            />
          )}
        </Campo>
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

/** La baja pide confirmación: no hay botón para deshacerla, solo volver a darlo de alta. */
function ConfirmarBaja(props: { producto: Producto; onBaja: () => void; onCancelar: () => void }) {
  const { producto, onBaja, onCancelar } = props
  const baja = useMutation({ mutationFn: () => desactivarProducto(producto.id), onSuccess: onBaja })
  return (
    <Dialogo titulo={`Dar de baja ${producto.descripcion}`} cerrable={!baja.isPending} onCerrar={onCancelar}>
      <p>
        Dejará de aparecer en la lista y en los documentos nuevos. Los documentos en que ya lo usaste no cambian, y si lo
        vuelves a vender puedes darlo de alta otra vez.
      </p>
      {baja.error && (
        <p className="error" role="alert">
          {mensajeDeError(baja.error)}
        </p>
      )}
      <div className="acciones">
        <button type="button" className="boton peligro" disabled={baja.isPending} onClick={() => baja.mutate()}>
          Sí, dar de baja
        </button>
        <button type="button" className="boton-secundario" disabled={baja.isPending} onClick={onCancelar}>
          Cancelar
        </button>
      </div>
    </Dialogo>
  )
}

/** El precio y el IVA van primero: en una ventana angosta, los botones de la fila tapan las últimas columnas. */
const COLUMNAS: readonly Columna<Producto>[] = [
  {
    titulo: 'Descripción',
    celda: (p) => (
      <>
        {p.descripcion}
        {p.numeroIdentificacion && <small className="ayuda">{p.numeroIdentificacion}</small>}
      </>
    ),
  },
  { titulo: 'Precio sin IVA', numerica: true, celda: (p) => <span className="monto">{enPesos(p.precioUnitario)}</span> },
  { titulo: 'IVA', celda: (p) => (p.iva ? IVAS[p.iva] : 'No lleva') },
  {
    titulo: 'Clave del SAT',
    celda: (p) => (
      <>
        {p.claveProdServ}
        <small className="ayuda">Unidad {p.claveUnidad}</small>
      </>
    ),
  },
]

type Abierto = { tipo: 'formulario'; producto?: Producto } | { tipo: 'precio' | 'baja'; producto: Producto }

/**
 * RF-COM-03 (S2, PR 8): Comercial › Productos y servicios. Todos los que entran los ven. AdministrarProductos permite
 * editarlos y darlos de baja; CambiarPrecios, cambiar su precio; y agregarlos exige los dos.
 */
export default function Productos() {
  const consultas = useQueryClient()
  const { estado } = useSesion()
  const puede = (permiso: Permiso) => estado.tipo === 'con-sesion' && tieneAlguno(estado.sesion, [permiso])
  const administra = puede('AdministrarProductos')
  const cambiaPrecios = puede('CambiarPrecios')
  const [texto, setTexto] = useState('')
  const buscar = useRetrasado(texto.trim())
  const [abierto, setAbierto] = useState<Abierto | null>(null)
  const [aviso, setAviso] = useState<string | null>(null)
  const { data, error, hasNextPage, isFetchingNextPage, isPlaceholderData, fetchNextPage } = useInfiniteQuery({
    queryKey: [CONSULTA, buscar],
    queryFn: ({ pageParam, signal }) => listarProductos(buscar, pageParam, signal),
    initialPageParam: undefined as string | undefined,
    getNextPageParam: (pagina) => pagina.siguienteCursor,
    // Mientras llega la búsqueda nueva se sigue viendo la anterior.
    placeholderData: keepPreviousData,
  })

  const abrir = (nuevo: Abierto) => {
    setAviso(null)
    setAbierto(nuevo)
  }
  const cerrarCon = (mensaje: string) => {
    setAbierto(null)
    setAviso(mensaje)
    void consultas.invalidateQueries({ queryKey: [CONSULTA] })
  }

  const acciones: Columna<Producto> = {
    titulo: 'Acciones',
    tituloOculto: true,
    celda: (producto) => (
      <div className="acciones">
        {cambiaPrecios && (
          <button
            type="button"
            className="boton-secundario"
            aria-label={`Cambiar el precio de ${producto.descripcion}`}
            onClick={() => abrir({ tipo: 'precio', producto })}
          >
            Cambiar precio
          </button>
        )}
        {administra && (
          <>
            <button
              type="button"
              className="boton-secundario"
              aria-label={`Editar ${producto.descripcion}`}
              onClick={() => abrir({ tipo: 'formulario', producto })}
            >
              Editar
            </button>
            <button
              type="button"
              className="boton-secundario"
              aria-label={`Dar de baja ${producto.descripcion}`}
              onClick={() => abrir({ tipo: 'baja', producto })}
            >
              Dar de baja
            </button>
          </>
        )}
      </div>
    ),
  }

  return (
    <>
      <h1>Productos y servicios</h1>
      <p className="subtitle">
        Lo que vendes, con su precio y las claves del SAT, para no volver a capturarlo al cotizar y facturar. Cada cambio
        queda en la bitácora.
      </p>
      {aviso && (
        <p className="aviso" role="status">
          {aviso}
        </p>
      )}
      <div className="barra-de-listado">
        <Campo etiqueta="Buscar por descripción, número o clave">
          {(control) => (
            <input
              {...control}
              type="search"
              value={texto}
              maxLength={100}
              onChange={(e) => setTexto(e.target.value)}
            />
          )}
        </Campo>
        {administra && cambiaPrecios && (
          <button type="button" className="boton" onClick={() => abrir({ tipo: 'formulario' })}>
            Agregar producto o servicio
          </button>
        )}
      </div>

      {abierto?.tipo === 'formulario' && (
        <FormularioDeProducto
          producto={abierto.producto}
          onCancelar={() => setAbierto(null)}
          onGuardado={(p) =>
            cerrarCon(abierto.producto ? `Datos de ${p.descripcion} guardados.` : `${p.descripcion} quedó en el catálogo.`)
          }
        />
      )}
      {abierto?.tipo === 'precio' && (
        <FormularioDePrecio
          producto={abierto.producto}
          onCancelar={() => setAbierto(null)}
          onGuardado={(p) => cerrarCon(`Precio de ${p.descripcion} guardado: ${enPesos(p.precioUnitario)}.`)}
        />
      )}
      {abierto?.tipo === 'baja' && (
        <ConfirmarBaja
          producto={abierto.producto}
          onCancelar={() => setAbierto(null)}
          onBaja={() => cerrarCon(`${abierto.producto.descripcion} quedó dado de baja.`)}
        />
      )}

      {error && (
        <p className="error" role="alert">
          {mensajeDeError(error)}
        </p>
      )}
      {data ? (
        <TablaConCursor
          etiqueta="Productos y servicios de la empresa"
          columnas={administra || cambiaPrecios ? [...COLUMNAS, acciones] : COLUMNAS}
          filas={data.pages.flatMap((p) => p.elementos)}
          vacia={buscar === '' ? 'Todavía no hay productos ni servicios.' : `Nada coincide con «${buscar}».`}
          actualizando={isPlaceholderData}
          hayMas={hasNextPage}
          cargandoMas={isFetchingNextPage}
          onCargarMas={() => void fetchNextPage()}
        />
      ) : (
        !error && (
          <p className="cargando" role="status">
            Cargando productos y servicios…
          </p>
        )
      )}
    </>
  )
}
