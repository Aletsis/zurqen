import { keepPreviousData, useInfiniteQuery, useMutation, useQueryClient } from '@tanstack/react-query'
import { useState } from 'react'
import { Controller, useForm, useWatch } from 'react-hook-form'
import { mensajeDeError } from '../../../compartido/api/errores.ts'
import type { ClaveSat } from '../../../compartido/catalogos/api.ts'
import SelectorDeCatalogo from '../../../compartido/catalogos/SelectorDeCatalogo.tsx'
import Dialogo from '../../../compartido/componentes/Dialogo.tsx'
import CamposDeDireccion from '../../../compartido/direcciones/CamposDeDireccion.tsx'
import {
  CAMPOS_DE_DIRECCION,
  type ValoresDeDireccion,
  valoresDeDireccion,
} from '../../../compartido/direcciones/direccion.ts'
import TablaConCursor, { type Columna } from '../../../compartido/componentes/TablaConCursor.tsx'
import { PUBLICO_EN_GENERAL, tieneRegimenDeCapital, tipoDePersona } from '../../../compartido/fiscal/rfc.ts'
import Campo from '../../../compartido/formularios/Campo.tsx'
import { mostrarErrores } from '../../../compartido/formularios/errores.ts'
import { useRetrasado } from '../../../compartido/formularios/useRetrasado.ts'
import { useSesion } from '../../../compartido/sesion/contexto.ts'
import { tieneAlguno } from '../../../compartido/sesion/permisos.ts'
import {
  type Cliente,
  crearCliente,
  desactivarCliente,
  editarCliente,
  listarClientes,
} from '../api.ts'
import DireccionesDeCliente from './DireccionesDeCliente.tsx'

const CONSULTA = 'clientes'

const CAMPOS_PROPIOS = ['nombre', 'correo', 'telefono', 'rfc', 'nombreFiscal', 'regimenFiscal', 'usoCfdi'] as const
const CAMPOS = [...CAMPOS_PROPIOS, ...CAMPOS_DE_DIRECCION.map((c) => `domicilio.${c}` as const)]

type Valores = Record<(typeof CAMPOS_PROPIOS)[number], string> & {
  conDatosFiscales: boolean
  domicilio: ValoresDeDireccion
}

/** Usos solo para recibos de nómina y de pago: el servidor no los admite para un cliente. */
const USOS_QUE_NO_SON_DE_CLIENTES = ['CN01', 'CP01']

/** Alta (sin `cliente`) o edición de un cliente; los errores del servidor van en su campo. */
function FormularioDeCliente(props: {
  cliente?: Cliente
  onGuardado: (guardado: Cliente) => void
  onCancelar: () => void
}) {
  const { cliente, onGuardado, onCancelar } = props
  const fiscales = cliente?.datosFiscales
  const titulo = cliente ? `Editar ${cliente.nombre}` : 'Agregar cliente'
  const [error, setError] = useState<string | null>(null)
  const form = useForm<Valores>({
    defaultValues: {
      nombre: cliente?.nombre ?? '',
      correo: cliente?.correo ?? '',
      telefono: cliente?.telefono ?? '',
      conDatosFiscales: !!fiscales,
      rfc: fiscales?.rfc ?? '',
      nombreFiscal: fiscales?.nombreFiscal ?? '',
      regimenFiscal: fiscales?.regimenFiscal ?? '',
      usoCfdi: fiscales?.usoCfdi ?? '',
      // Los clientes de antes del domicilio completo solo tienen el código postal.
      domicilio: { ...valoresDeDireccion(fiscales?.domicilio), codigoPostal: fiscales?.codigoPostal ?? '' },
    },
  })
  const { errors, isSubmitting } = form.formState
  const [conDatosFiscales, rfc, nombreFiscal] = useWatch({
    control: form.control,
    name: ['conDatosFiscales', 'rfc', 'nombreFiscal'],
  })
  const esPublico = rfc.trim().toUpperCase() === PUBLICO_EN_GENERAL
  const persona = tipoDePersona(rfc)
  const aplica = (c: ClaveSat) => persona === null || c.atributos[persona] === 'true'

  /** El régimen y el uso del público en general los fija el SAT: se llenan solos. */
  function alCambiarRfc(valor: string) {
    if (valor.trim().toUpperCase() !== PUBLICO_EN_GENERAL) return
    form.setValue('regimenFiscal', '616')
    form.setValue('usoCfdi', 'S01')
    if (form.getValues('nombreFiscal').trim() === '') form.setValue('nombreFiscal', 'PUBLICO EN GENERAL')
  }

  const guardar = form.handleSubmit(async (valores) => {
    const { nombre, correo, telefono, conDatosFiscales: con, domicilio, ...capturados } = valores
    // Del público en general basta el código postal: lo demás, aunque se haya escrito antes, no se manda.
    const capturado = esPublico ? { ...valoresDeDireccion(), codigoPostal: domicilio.codigoPostal } : domicilio
    const datos = { nombre, datosFiscales: con ? { ...capturados, domicilio: capturado } : null, correo, telefono }
    setError(null)
    try {
      onGuardado(await (cliente ? editarCliente(cliente.id, datos) : crearCliente(datos)))
    } catch (e) {
      setError(mostrarErrores(e, CAMPOS, form.setError))
    }
  })

  return (
    <Dialogo titulo={titulo} cerrable={!isSubmitting} onCerrar={onCancelar}>
      <form aria-label={titulo} onSubmit={(e) => void guardar(e)}>
        <Campo
          etiqueta="Nombre"
          error={errors.nombre?.message}
          ayuda="Como lo conocen en la empresa. Puede ser su nombre comercial."
        >
          {(control) => (
            <input {...control} {...form.register('nombre')} required maxLength={300} readOnly={isSubmitting} />
          )}
        </Campo>
        {/* type="text": el navegador no valida por su cuenta; el error del servidor sale en el campo. */}
        <Campo etiqueta="Correo (opcional)" error={errors.correo?.message}>
          {(control) => (
            <input
              {...control}
              {...form.register('correo')}
              inputMode="email"
              maxLength={254}
              autoCapitalize="none"
              spellCheck={false}
              readOnly={isSubmitting}
            />
          )}
        </Campo>
        <Campo etiqueta="Teléfono (opcional)" error={errors.telefono?.message} ayuda="10 dígitos.">
          {(control) => (
            <input {...control} {...form.register('telefono')} inputMode="tel" maxLength={25} readOnly={isSubmitting} />
          )}
        </Campo>
        <label className="permiso">
          <input
            type="checkbox"
            {...form.register('conDatosFiscales')}
            disabled={isSubmitting}
            aria-describedby="ayuda-datos-fiscales"
          />
          <span>Tiene datos fiscales</span>
        </label>
        <small id="ayuda-datos-fiscales" className="ayuda">
          {conDatosFiscales
            ? 'Cópialos de su constancia de situación fiscal.'
            : fiscales
              ? 'Al guardar se quitarán los que tiene y ya no se le podrá facturar a su nombre.'
              : 'Hacen falta para facturarle a su nombre. Puedes agregarlos después.'}
        </small>
        {conDatosFiscales && (
          <>
            <Campo
              etiqueta="RFC"
              error={errors.rfc?.message}
              ayuda={
                esPublico ? 'Público en general' : persona && (persona === 'moral' ? 'Persona moral' : 'Persona física')
              }
            >
              {(control) => (
                <input
                  {...control}
                  {...form.register('rfc', { onChange: (e: { target: { value: string } }) => alCambiarRfc(e.target.value) })}
                  required
                  maxLength={13}
                  autoCapitalize="characters"
                  spellCheck={false}
                  readOnly={isSubmitting}
                />
              )}
            </Campo>
            <Campo
              etiqueta="Nombre fiscal"
              error={errors.nombreFiscal?.message}
              ayuda={
                tieneRegimenDeCapital(nombreFiscal)
                  ? 'Revisa su constancia: en el CFDI 4.0 el nombre va sin el tipo de sociedad, como "S.A. de C.V."'
                  : 'Exactamente como aparece en su constancia de situación fiscal.'
              }
            >
              {(control) => (
                <input {...control} {...form.register('nombreFiscal')} required maxLength={300} readOnly={isSubmitting} />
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
                  aplica={aplica}
                  error={errors.regimenFiscal?.message}
                  ref={field.ref}
                  onCambio={field.onChange}
                />
              )}
            />
            <Controller
              control={form.control}
              name="usoCfdi"
              render={({ field }) => (
                <SelectorDeCatalogo
                  catalogo="UsoCfdi"
                  etiqueta="Uso de CFDI por defecto"
                  valor={field.value}
                  aplica={(c) => aplica(c) && !USOS_QUE_NO_SON_DE_CLIENTES.includes(c.clave)}
                  error={errors.usoCfdi?.message}
                  ref={field.ref}
                  onCambio={field.onChange}
                />
              )}
            />
            <CamposDeDireccion
              form={form}
              prefijo="domicilio"
              titulo="Domicilio fiscal"
              deshabilitado={isSubmitting}
              soloCodigoPostal={esPublico}
              ayuda={
                esPublico
                  ? 'Del público en general basta el código postal.'
                  : fiscales && !fiscales.domicilio
                    ? 'Falta su domicilio fiscal: cópialo de su constancia.'
                    : undefined
              }
            />
          </>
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

/** La baja pide confirmación: no hay botón para deshacerla, solo volver a dar de alta al cliente. */
function ConfirmarBaja(props: { cliente: Cliente; onBaja: () => void; onCancelar: () => void }) {
  const { cliente, onBaja, onCancelar } = props
  const baja = useMutation({ mutationFn: () => desactivarCliente(cliente.id), onSuccess: onBaja })
  return (
    <Dialogo titulo={`Dar de baja a ${cliente.nombre}`} cerrable={!baja.isPending} onCerrar={onCancelar}>
      <p>
        Dejará de aparecer en la lista y en los documentos nuevos. Lo que ya le emitiste se conserva, y si regresa puedes
        volver a darlo de alta.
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

const COLUMNAS: readonly Columna<Cliente>[] = [
  {
    titulo: 'Nombre',
    celda: ({ nombre, datosFiscales }) => (
      <>
        {nombre}{' '}
        {datosFiscales && datosFiscales.nombreFiscal !== nombre && (
          <small className="ayuda">{datosFiscales.nombreFiscal}</small>
        )}
      </>
    ),
  },
  {
    titulo: 'RFC',
    celda: ({ datosFiscales: f }) => {
      if (!f) return <span className="etiqueta suelta">Faltan datos fiscales</span>
      if (f.domicilio || f.rfc === PUBLICO_EN_GENERAL) return f.rfc
      return (
        <>
          {f.rfc} <span className="etiqueta suelta">Falta el domicilio fiscal</span>
        </>
      )
    },
  },
  { titulo: 'Régimen', celda: (c) => c.datosFiscales?.regimenFiscal },
  { titulo: 'C.P.', celda: (c) => c.datosFiscales?.codigoPostal },
  { titulo: 'Uso de CFDI', celda: (c) => c.datosFiscales?.usoCfdi },
  { titulo: 'Correo', celda: (c) => c.correo },
  { titulo: 'Teléfono', celda: (c) => c.telefono },
]

type Abierto =
  | { tipo: 'formulario'; cliente?: Cliente }
  | { tipo: 'baja'; cliente: Cliente }
  | { tipo: 'direcciones'; cliente: Cliente }

/**
 * RF-COM-01 y RF-COM-02 (S2, PR 7): Comercial › Clientes. Todos los que entran los ven; solo AdministrarClientes permite
 * agregarlos, editarlos y darlos de baja.
 */
export default function Clientes() {
  const consultas = useQueryClient()
  const { estado } = useSesion()
  const administra = estado.tipo === 'con-sesion' && tieneAlguno(estado.sesion, ['AdministrarClientes'])
  const [texto, setTexto] = useState('')
  const buscar = useRetrasado(texto.trim())
  const [abierto, setAbierto] = useState<Abierto | null>(null)
  const [aviso, setAviso] = useState<string | null>(null)
  const { data, error, hasNextPage, isFetchingNextPage, isPlaceholderData, fetchNextPage } = useInfiniteQuery({
    queryKey: [CONSULTA, buscar],
    queryFn: ({ pageParam, signal }) => listarClientes(buscar, pageParam, signal),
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

  const acciones: Columna<Cliente> = {
    titulo: 'Acciones',
    tituloOculto: true,
    celda: (cliente) => (
      <div className="acciones">
        <button
          type="button"
          className="boton-secundario"
          aria-label={`Direcciones de ${cliente.nombre}`}
          onClick={() => abrir({ tipo: 'direcciones', cliente })}
        >
          Direcciones
        </button>
        {administra && (
          <>
            <button
              type="button"
              className="boton-secundario"
              aria-label={`Editar ${cliente.nombre}`}
              onClick={() => abrir({ tipo: 'formulario', cliente })}
            >
              Editar
            </button>
            <button
              type="button"
              className="boton-secundario"
              aria-label={`Dar de baja a ${cliente.nombre}`}
              onClick={() => abrir({ tipo: 'baja', cliente })}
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
      <h1>Clientes</h1>
      <p className="subtitle">
        A quién le cotizas, vendes y facturas, y dónde le entregas o le das servicio. Para facturarle a su nombre hacen
        falta sus datos fiscales. Cada cambio queda en la bitácora.
      </p>
      {aviso && (
        <p className="aviso" role="status">
          {aviso}
        </p>
      )}
      <div className="barra-de-listado">
        <Campo etiqueta="Buscar por RFC o nombre">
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
        {administra && (
          <button type="button" className="boton" onClick={() => abrir({ tipo: 'formulario' })}>
            Agregar cliente
          </button>
        )}
      </div>

      {abierto?.tipo === 'formulario' && (
        <FormularioDeCliente
          cliente={abierto.cliente}
          onCancelar={() => setAbierto(null)}
          onGuardado={(c) =>
            cerrarCon(abierto.cliente ? `Datos de ${c.nombre} guardados.` : `${c.nombre} quedó agregado.`)
          }
        />
      )}
      {abierto?.tipo === 'direcciones' && (
        <DireccionesDeCliente cliente={abierto.cliente} administra={administra} onCerrar={() => setAbierto(null)} />
      )}
      {abierto?.tipo === 'baja' && (
        <ConfirmarBaja
          cliente={abierto.cliente}
          onCancelar={() => setAbierto(null)}
          onBaja={() => cerrarCon(`${abierto.cliente.nombre} quedó dado de baja.`)}
        />
      )}

      {error && (
        <p className="error" role="alert">
          {mensajeDeError(error)}
        </p>
      )}
      {data ? (
        <TablaConCursor
          etiqueta="Clientes de la empresa"
          columnas={[...COLUMNAS, acciones]}
          filas={data.pages.flatMap((p) => p.elementos)}
          vacia={buscar === '' ? 'Todavía no hay clientes.' : `Ningún cliente coincide con «${buscar}».`}
          actualizando={isPlaceholderData}
          hayMas={hasNextPage}
          cargandoMas={isFetchingNextPage}
          onCargarMas={() => void fetchNextPage()}
        />
      ) : (
        !error && (
          <p className="cargando" role="status">
            Cargando clientes…
          </p>
        )
      )}
    </>
  )
}
