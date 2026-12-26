import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../../compartido/api/errores.ts'
import type { ContextoDeSesion } from '../../../compartido/sesion/contexto.ts'
import { ConContexto } from '../../../pruebas/ConContexto.tsx'
import { ALMACEN, FUNCIONES, matrizDePrueba } from '../../../pruebas/permisos.ts'
import { conSesion, contextoFalso } from '../../../pruebas/sesion.ts'
import { cambiarPermisos, crearFuncion, eliminarFuncion, obtenerPermisos, renombrarFuncion } from '../api.ts'
import FuncionesYPermisos from './FuncionesYPermisos.tsx'

vi.mock('../api.ts', () => ({
  obtenerPermisos: vi.fn(),
  cambiarPermisos: vi.fn(),
  crearFuncion: vi.fn(),
  renombrarFuncion: vi.fn(),
  eliminarFuncion: vi.fn(),
}))

const obtener = vi.mocked(obtenerPermisos)
const cambiar = vi.mocked(cambiarPermisos)
const crear = vi.mocked(crearFuncion)
const renombrar = vi.mocked(renombrarFuncion)
const eliminar = vi.mocked(eliminarFuncion)

function renderCon(valor: ContextoDeSesion = contextoFalso(conSesion())) {
  render(
    <ConContexto valor={valor}>
      <FuncionesYPermisos />
    </ConContexto>,
  )
  return valor
}

const casilla = (nombre: string) => screen.getByRole<HTMLInputElement>('checkbox', { name: nombre })
const selector = () => screen.getByRole<HTMLSelectElement>('combobox', { name: 'Función' })
const elegir = (nombre: string) =>
  fireEvent.change(selector(), {
    target: { value: within(selector()).getByRole<HTMLOptionElement>('option', { name: nombre }).value },
  })
const guardar = () => screen.getByRole('button', { name: 'Guardar cambios' })
const boton = (nombre: string) => screen.getByRole<HTMLButtonElement>('button', { name: nombre })
const nombre = () => screen.getByLabelText<HTMLInputElement>('Nombre')
const elegida = () => selector().selectedOptions[0].textContent
const esc = () => fireEvent(screen.getByRole('dialog'), new Event('cancel', { cancelable: true }))
const descartar = () => screen.getByRole('button', { name: 'Descartar cambios' })

describe('FuncionesYPermisos (RF-NUC-03)', () => {
  beforeEach(() => {
    obtener.mockReset().mockResolvedValue(matrizDePrueba())
    for (const falsa of [cambiar, crear, renombrar, eliminar]) falsa.mockReset()
  })

  it('elige una función y muestra sus permisos agrupados como los describe el catálogo', async () => {
    renderCon()

    expect((await screen.findAllByRole('option')).map((o) => o.textContent)).toEqual([
      'Ventas',
      'Administración',
      'Dirección',
    ])
    expect(selector().value).toBe('0')
    expect(selector()).toHaveAccessibleDescription('Basada en la plantilla Ventas.')
    expect(screen.getAllByRole('group').map((g) => within(g).getByText(/./, { selector: 'legend' }).textContent)).toEqual(
      ['Empresa', 'Usuarios y seguridad', 'Facturación', 'Seguridad'],
    )
    const facturacion = screen.getByRole('group', { name: 'Facturación' })
    expect(within(facturacion).getAllByRole('checkbox').map((c) => c.getAttribute('aria-labelledby'))).toEqual([
      'nombre-AdministrarSeries',
      'nombre-VerFacturas',
      'nombre-Timbrar',
      'nombre-Cancelar',
      'nombre-ConfigurarPac',
      'nombre-ConfigurarTextosDelPdf',
    ])
    expect(casilla('Timbrar facturas')).toHaveAccessibleDescription('Enviar al PAC.')
    expect(casilla('Timbrar facturas').checked).toBe(false)
    expect(casilla('Segundo factor obligatorio').checked).toBe(false)
    expect(casilla('Segundo factor obligatorio')).toBeEnabled()
    expect(casilla('Segundo factor obligatorio')).toHaveAccessibleDescription(
      'Quien tenga esta función debe activar la app de autenticación antes de usar ZURQEN.',
    )
    expect(obtener).toHaveBeenCalledWith(expect.any(AbortSignal))
  })

  it('al cambiar de función muestra lo que tiene esa función', async () => {
    renderCon()
    await screen.findAllByRole('option')

    elegir('Administración')

    expect(screen.getByText('Basada en la plantilla Administración.')).toBeInTheDocument()
    expect(casilla('Ver la bitácora').checked).toBe(true)
    expect(casilla('Configurar la empresa').checked).toBe(false)
    expect(screen.queryByText('Con candado')).not.toBeInTheDocument()
  })

  it('una función sin plantilla lo dice', async () => {
    obtener.mockResolvedValue(matrizDePrueba({}, {}, true))
    renderCon()
    await screen.findAllByRole('option')

    elegir(ALMACEN.nombre)

    expect(screen.getByText('Sin plantilla: empezó sin permisos.')).toBeInTheDocument()
    expect(screen.getAllByRole('checkbox').every((c) => !(c as HTMLInputElement).checked)).toBe(true)
  })

  it('un permiso que no llegó para la función se muestra sin marcar, sin candado ni marca', async () => {
    const matriz = matrizDePrueba()
    matriz.funciones[0].permisos = matriz.funciones[0].permisos.filter((p) => p.permiso !== 'Timbrar')
    obtener.mockResolvedValue(matriz)
    renderCon()
    await screen.findAllByRole('option')

    expect(casilla('Timbrar facturas').checked).toBe(false)
    expect(casilla('Timbrar facturas')).toBeEnabled()
    expect(screen.queryByText('Distinto de la plantilla')).not.toBeInTheDocument()
  })

  it('mientras carga lo dice', () => {
    obtener.mockReturnValue(new Promise(() => {}))
    renderCon()

    expect(screen.getByRole('status')).toHaveTextContent('Cargando permisos…')
  })

  it('deshabilita los candados de Dirección con su explicación', async () => {
    renderCon()
    await screen.findAllByRole('option')

    elegir('Dirección')

    const candado = casilla('Administrar usuarios')
    expect(candado).toBeDisabled()
    expect(candado.closest('label')).toHaveAttribute('title', expect.stringContaining('Dirección siempre lo conserva'))
    expect(screen.getAllByText('Con candado')).toHaveLength(6)
    expect(casilla('Segundo factor obligatorio')).toBeDisabled()
    expect(casilla('Segundo factor obligatorio').closest('label')).toHaveAttribute('title')
    expect(casilla('Timbrar facturas')).toBeEnabled()
    expect(casilla('Timbrar facturas').closest('label')).not.toHaveAttribute('title')
  })

  it('marca lo que difiere de la plantilla', async () => {
    obtener.mockResolvedValue(matrizDePrueba({ Ventas: ['VerFacturas'] }))
    renderCon()
    await screen.findAllByRole('option')

    expect(screen.getAllByText('Distinto de la plantilla')).toHaveLength(1)
    fireEvent.click(casilla('Timbrar facturas'))
    expect(screen.getAllByText('Distinto de la plantilla')).toHaveLength(2)
    fireEvent.click(casilla('Ver facturas'))
    expect(screen.getAllByText('Distinto de la plantilla')).toHaveLength(1)
  })

  it('sin cambios no deja guardar ni descartar', async () => {
    renderCon()

    await screen.findAllByRole('option')
    expect(guardar()).toBeDisabled()
    expect(descartar()).toBeDisabled()
  })

  it('guarda solo las funciones que cambiaron, aunque se editen varias, avisa y recarga la sesión', async () => {
    cambiar.mockResolvedValue(
      matrizDePrueba({ Ventas: ['VerFacturas', 'Timbrar'] }, { Ventas: true, Administracion: true }),
    )
    const valor = renderCon()
    await screen.findAllByRole('option')

    fireEvent.click(casilla('Ver facturas'))
    fireEvent.click(casilla('Segundo factor obligatorio'))
    elegir('Administración')
    fireEvent.click(casilla('Segundo factor obligatorio'))
    expect(within(selector()).getAllByRole('option').map((o) => o.textContent)).toEqual([
      'Ventas (sin guardar)',
      'Administración (sin guardar)',
      'Dirección',
    ])
    fireEvent.click(guardar())

    expect(screen.getByRole('button', { name: 'Guardando…' })).toBeDisabled()
    expect(casilla('Ver facturas')).toBeDisabled()
    expect(await screen.findByRole('status')).toHaveTextContent(
      'Cambios guardados. Aplican en el siguiente clic de cada persona.',
    )
    expect(cambiar).toHaveBeenCalledWith([
      { funcionId: FUNCIONES.Ventas.id, permisos: ['VerFacturas'], segundoFactorObligatorio: true },
      {
        funcionId: FUNCIONES.Administracion.id,
        permisos: ['VerBitacora', 'AdministrarSeries', 'VerFacturas', 'Timbrar', 'Cancelar', 'ConfigurarTextosDelPdf'],
        segundoFactorObligatorio: true,
      },
    ])
    expect(valor.recargar).toHaveBeenCalled()
    expect(casilla('Segundo factor obligatorio').checked).toBe(true)
    elegir('Ventas')
    expect(casilla('Timbrar facturas').checked).toBe(true)
    expect(within(selector()).getAllByRole('option').map((o) => o.textContent)).toEqual([
      'Ventas',
      'Administración',
      'Dirección',
    ])
    expect(guardar()).toBeDisabled()
  })

  it('quitar un permiso lo saca de la lista de la función', async () => {
    cambiar.mockResolvedValue(matrizDePrueba())
    renderCon()
    await screen.findAllByRole('option')

    elegir('Administración')
    fireEvent.click(casilla('Timbrar facturas'))
    fireEvent.click(guardar())

    await waitFor(() =>
      expect(cambiar).toHaveBeenCalledWith([
        {
          funcionId: FUNCIONES.Administracion.id,
          permisos: ['VerBitacora', 'AdministrarSeries', 'VerFacturas', 'Cancelar', 'ConfigurarTextosDelPdf'],
          segundoFactorObligatorio: false,
        },
      ]),
    )
  })

  it('volver a marcar lo que estaba deja todo sin cambios', async () => {
    renderCon()
    await screen.findAllByRole('option')

    fireEvent.click(casilla('Cancelar facturas'))
    expect(guardar()).toBeEnabled()
    fireEvent.click(casilla('Cancelar facturas'))

    expect(guardar()).toBeDisabled()
  })

  it('cambiar la cantidad de permisos cuenta como cambio aunque coincidan los primeros', async () => {
    renderCon()
    await screen.findAllByRole('option')
    elegir('Administración')

    fireEvent.click(casilla('Configurar la empresa'))

    expect(guardar()).toBeEnabled()
  })

  it('descartar regresa a lo guardado', async () => {
    renderCon()
    await screen.findAllByRole('option')

    fireEvent.click(casilla('Cancelar facturas'))
    fireEvent.click(descartar())

    expect(casilla('Cancelar facturas').checked).toBe(false)
    expect(guardar()).toBeDisabled()
  })

  it('muestra el mensaje del servidor si no se pudo guardar y conserva lo elegido', async () => {
    cambiar.mockRejectedValue(new ApiError(422, 'El segundo factor siempre es obligatorio para Dirección.'))
    const valor = renderCon()
    await screen.findAllByRole('option')
    elegir('Dirección')

    fireEvent.click(casilla('Timbrar facturas'))
    fireEvent.click(guardar())

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'El segundo factor siempre es obligatorio para Dirección.',
    )
    expect(casilla('Timbrar facturas').checked).toBe(false)
    expect(guardar()).toBeEnabled()
    expect(valor.recargar).not.toHaveBeenCalled()

    fireEvent.click(casilla('Cancelar facturas'))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('descartar después de un error lo borra', async () => {
    cambiar.mockRejectedValue(new ApiError(409, 'Alguien más cambió los permisos al mismo tiempo.'))
    renderCon()
    await screen.findAllByRole('option')
    fireEvent.click(casilla('Timbrar facturas'))
    fireEvent.click(guardar())
    await screen.findByRole('alert')

    fireEvent.click(descartar())

    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(casilla('Timbrar facturas').checked).toBe(false)
  })

  it('un error que no es de la API muestra un mensaje genérico', async () => {
    cambiar.mockRejectedValue('sin red')
    renderCon()
    await screen.findAllByRole('option')

    fireEvent.click(casilla('Timbrar facturas'))
    fireEvent.click(guardar())

    expect(await screen.findByRole('alert')).toHaveTextContent('No se pudo completar la operación.')
  })

  it('si no puede cargar los permisos muestra el motivo', async () => {
    obtener.mockRejectedValue(new ApiError(403, 'No tienes permiso para realizar esta acción.'))
    renderCon()

    expect(await screen.findByRole('alert')).toHaveTextContent('No tienes permiso para realizar esta acción.')
    expect(screen.getByRole('heading', { name: 'Funciones y permisos' })).toBeInTheDocument()
    expect(screen.queryByRole('combobox')).not.toBeInTheDocument()
  })

  it('un aviso desaparece al hacer otro cambio', async () => {
    cambiar.mockResolvedValue(matrizDePrueba({ Ventas: ['Timbrar'] }))
    renderCon()
    await screen.findAllByRole('option')
    fireEvent.click(casilla('Timbrar facturas'))
    fireEvent.click(guardar())
    await screen.findByRole('status')

    fireEvent.click(casilla('Cancelar facturas'))

    expect(screen.queryByRole('status')).not.toBeInTheDocument()
  })

  describe('funciones propias', () => {
    const conAlmacen = matrizDePrueba({}, {}, true)

    it('agrega una, la deja elegida y conserva lo que no se ha guardado en otras', async () => {
      let terminar: (m: typeof conAlmacen) => void = () => {}
      crear.mockReturnValue(new Promise((r) => (terminar = r)))
      renderCon()
      await screen.findAllByRole('option')
      fireEvent.click(casilla('Ver facturas'))

      fireEvent.click(boton('Agregar función'))
      expect(screen.getByRole('dialog', { name: 'Agregar función' })).toBeInTheDocument()
      expect(nombre()).toHaveValue('')
      expect(nombre()).toBeRequired()
      expect(nombre()).toHaveAccessibleDescription('Por ejemplo, Almacén o Cobranza.')
      const plantilla = screen.getByLabelText('Empezar con los permisos de')
      expect(within(plantilla).getAllByRole('option').map((o) => o.textContent)).toEqual([
        'Ninguno: los elijo yo',
        'Plantilla Ventas',
        'Plantilla Administración',
      ])
      fireEvent.change(nombre(), { target: { value: 'Almacén' } })
      fireEvent.click(boton('Guardar'))
      expect(await screen.findByRole('button', { name: 'Guardando…' })).toBeDisabled()
      expect(boton('Cancelar')).toBeDisabled()
      esc()
      expect(screen.getByRole('dialog')).toBeInTheDocument()
      terminar(conAlmacen)

      expect(await screen.findByRole('status')).toHaveTextContent(
        'Función Almacén agregada. Revisa sus permisos y asígnala en Usuarios.',
      )
      expect(crear).toHaveBeenCalledWith({ nombre: 'Almacén', plantilla: null })
      expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
      expect(elegida()).toBe('Almacén')
      elegir('Ventas (sin guardar)')
      expect(casilla('Ver facturas').checked).toBe(true)
    })

    it('puede empezar con una plantilla y dice los errores en su campo', async () => {
      crear.mockRejectedValueOnce(
        new ApiError(400, 'Revisa.', { errors: { nombre: ['Nombre malo.'], plantilla: ['Plantilla mala.'] } }),
      )
      crear.mockRejectedValueOnce(new ApiError(409, 'Ya hay una función que se llama Ventas.'))
      crear.mockReturnValueOnce(new Promise(() => {}))
      renderCon()
      await screen.findAllByRole('option')
      fireEvent.click(boton('Agregar función'))
      fireEvent.change(nombre(), { target: { value: 'ventas' } })
      fireEvent.change(screen.getByLabelText('Empezar con los permisos de'), { target: { value: 'Ventas' } })

      fireEvent.click(boton('Guardar'))
      expect(await screen.findByText('Nombre malo.')).toBeInTheDocument()
      expect(screen.getByText('Plantilla mala.')).toBeInTheDocument()
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
      expect(crear).toHaveBeenCalledWith({ nombre: 'ventas', plantilla: 'Ventas' })

      fireEvent.click(boton('Guardar'))
      expect(await screen.findByRole('alert')).toHaveTextContent('Ya hay una función que se llama Ventas.')
      fireEvent.click(boton('Guardar'))
      await waitFor(() => expect(screen.queryByRole('alert')).not.toBeInTheDocument())
    })

    it('renombra la elegida sin cambiarla', async () => {
      obtener.mockResolvedValue(conAlmacen)
      const nueva = matrizDePrueba({}, {}, true)
      nueva.funciones[3].nombre = 'Bodega'
      renombrar.mockResolvedValue(nueva)
      renderCon()
      await screen.findAllByRole('option')
      elegir('Almacén')

      fireEvent.click(boton('Renombrar'))
      expect(screen.getByRole('dialog', { name: 'Renombrar Almacén' })).toBeInTheDocument()
      expect(nombre()).toHaveValue('Almacén')
      expect(nombre()).toHaveAccessibleDescription('Quienes tienen esta función la conservan.')
      expect(screen.queryByLabelText('Empezar con los permisos de')).not.toBeInTheDocument()
      fireEvent.click(boton('Cancelar'))
      expect(screen.queryByRole('dialog')).not.toBeInTheDocument()

      fireEvent.click(boton('Renombrar'))
      fireEvent.change(nombre(), { target: { value: 'Bodega' } })
      fireEvent.click(boton('Guardar'))

      expect(await screen.findByRole('status')).toHaveTextContent('Nombre de la función guardado.')
      expect(renombrar).toHaveBeenCalledWith(ALMACEN.id, 'Bodega')
      expect(crear).not.toHaveBeenCalled()
      expect(elegida()).toBe('Bodega')
    })

    it('elimina con confirmación, y si alguien la tiene dice por qué no', async () => {
      obtener.mockResolvedValue(conAlmacen)
      let terminar: (m: typeof conAlmacen) => void = () => {}
      eliminar
        .mockRejectedValueOnce(new ApiError(422, 'Una persona tiene esta función.'))
        .mockReturnValueOnce(new Promise((r) => (terminar = r)))
      renderCon()
      await screen.findAllByRole('option')
      elegir('Almacén')

      fireEvent.click(boton('Eliminar'))
      expect(screen.getByRole('dialog', { name: 'Eliminar Almacén' })).toHaveTextContent('no se puede deshacer')
      fireEvent.click(boton('Cancelar'))
      expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
      expect(eliminar).not.toHaveBeenCalled()

      fireEvent.click(boton('Eliminar'))
      fireEvent.click(boton('Sí, eliminar'))
      expect(await screen.findByRole('alert')).toHaveTextContent('Una persona tiene esta función.')
      fireEvent.click(boton('Sí, eliminar'))
      await waitFor(() => expect(boton('Sí, eliminar')).toBeDisabled())
      expect(boton('Cancelar')).toBeDisabled()
      esc()
      expect(screen.getByRole('dialog')).toBeInTheDocument()
      terminar(matrizDePrueba())

      expect(await screen.findByRole('status')).toHaveTextContent('Función Almacén eliminada.')
      expect(eliminar).toHaveBeenCalledWith(ALMACEN.id)
      expect(elegida()).toBe('Ventas')
      expect(screen.queryByRole('option', { name: 'Almacén' })).not.toBeInTheDocument()

      fireEvent.click(boton('Agregar función'))
      expect(screen.queryByRole('status')).not.toBeInTheDocument()
      esc()
      expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    })

    it('Dirección no se renombra ni se elimina, y mientras se guarda no se cambia ninguna', async () => {
      cambiar.mockReturnValue(new Promise(() => {}))
      renderCon()
      await screen.findAllByRole('option')
      elegir('Dirección')
      expect(screen.queryByRole('button', { name: 'Renombrar' })).not.toBeInTheDocument()
      expect(screen.queryByRole('button', { name: 'Eliminar' })).not.toBeInTheDocument()

      elegir('Ventas')
      fireEvent.click(casilla('Ver facturas'))
      fireEvent.click(guardar())

      expect(['Agregar función', 'Renombrar', 'Eliminar'].map((b) => boton(b).disabled)).toEqual([true, true, true])
    })
  })
})
