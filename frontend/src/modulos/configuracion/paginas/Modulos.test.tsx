import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../../compartido/api/errores.ts'
import type { ContextoDeSesion } from '../../../compartido/sesion/contexto.ts'
import { ConContexto } from '../../../pruebas/ConContexto.tsx'
import { modulosDePrueba } from '../../../pruebas/modulos.ts'
import { conSesion, contextoFalso } from '../../../pruebas/sesion.ts'
import { cambiarModulo, listarModulos } from '../api.ts'
import Modulos from './Modulos.tsx'

vi.mock('../api.ts', () => ({ listarModulos: vi.fn(), cambiarModulo: vi.fn() }))

const listar = vi.mocked(listarModulos)
const cambiar = vi.mocked(cambiarModulo)

function renderCon(valor: ContextoDeSesion = contextoFalso(conSesion())) {
  render(
    <ConContexto valor={valor}>
      <Modulos />
    </ConContexto>,
  )
  return valor
}

const tarjeta = async (nombre: string) => screen.findByRole('listitem', { name: nombre })
const boton = (t: HTMLElement, nombre: string) => within(t).getByRole('button', { name: nombre })

describe('Modulos (RF-NUC-13)', () => {
  beforeEach(() => {
    listar.mockReset().mockResolvedValue(modulosDePrueba())
    cambiar.mockReset()
  })

  it('muestra cada módulo con su estado, sus dependencias y lo que impide cambiarlo', async () => {
    renderCon()

    expect(screen.getByRole('status')).toHaveTextContent('Cargando módulos…')
    const nucleo = await tarjeta('Núcleo')
    expect(within(nucleo).getByText('Siempre activo')).toBeInTheDocument()
    expect(within(nucleo).queryByRole('button')).not.toBeInTheDocument()
    const comercial = await tarjeta('Comercial')
    expect(within(comercial).getByText('Inactivo')).toBeInTheDocument()
    expect(within(comercial).getByText('Clientes y cotizaciones.')).toBeInTheDocument()
    expect(boton(comercial, 'Activar')).toBeEnabled()
    const facturacion = await tarjeta('Facturación')
    expect(within(facturacion).getByText('Necesita: Comercial.')).toBeInTheDocument()
    expect(within(facturacion).getByText('Para activarlo, primero activa: Comercial.')).toBeInTheDocument()
    expect(boton(facturacion, 'Activar')).toBeDisabled()
  })

  it('activar guarda, avisa y vuelve a leer la sesión para el menú', async () => {
    cambiar.mockResolvedValue(modulosDePrueba(['comercial']))
    const contexto = renderCon()

    fireEvent.click(boton(await tarjeta('Comercial'), 'Activar'))

    expect(await screen.findByRole('status')).toHaveTextContent('Comercial quedó activo.')
    expect(cambiar).toHaveBeenCalledWith('comercial', true)
    expect(within(await tarjeta('Comercial')).getByText('Activo')).toBeInTheDocument()
    expect(boton(await tarjeta('Facturación'), 'Activar')).toBeEnabled()
    expect(contexto.recargar).toHaveBeenCalledTimes(1)
  })

  it('desactivar pide confirmación y explica que los datos se conservan', async () => {
    listar.mockResolvedValue(modulosDePrueba(['comercial']))
    cambiar.mockResolvedValue(modulosDePrueba())
    const contexto = renderCon()
    const comercial = await tarjeta('Comercial')

    fireEvent.click(boton(comercial, 'Desactivar'))

    const confirmacion = within(comercial).getByRole('group', { name: 'Confirmar desactivar Comercial' })
    expect(confirmacion).toHaveTextContent(
      'Comercial dejará de verse en el menú de todas las personas y sus permisos dejarán de aplicar. Sus datos se ' +
        'conservan: al volver a activarlo, todo sigue como estaba.',
    )
    expect(cambiar).not.toHaveBeenCalled()

    fireEvent.click(within(confirmacion).getByRole('button', { name: 'Sí, desactivar' }))

    expect(await screen.findByRole('status')).toHaveTextContent('Comercial quedó desactivado; sus datos se conservan.')
    expect(cambiar).toHaveBeenCalledWith('comercial', false)
    expect(within(comercial).queryByRole('group')).not.toBeInTheDocument()
    expect(contexto.recargar).toHaveBeenCalledTimes(1)
  })

  it('cancelar la confirmación no cambia nada', async () => {
    listar.mockResolvedValue(modulosDePrueba(['comercial']))
    renderCon()
    const comercial = await tarjeta('Comercial')

    fireEvent.click(boton(comercial, 'Desactivar'))
    fireEvent.click(boton(comercial, 'Cancelar'))

    expect(within(comercial).queryByRole('group')).not.toBeInTheDocument()
    expect(boton(comercial, 'Desactivar')).toBeEnabled()
    expect(cambiar).not.toHaveBeenCalled()
  })

  it('no deja desactivar un módulo del que depende otro activo', async () => {
    listar.mockResolvedValue(modulosDePrueba(['comercial', 'facturacion']))
    renderCon()

    const comercial = await tarjeta('Comercial')

    expect(within(comercial).getByText('Para desactivarlo, primero desactiva: Facturación.')).toBeInTheDocument()
    expect(boton(comercial, 'Desactivar')).toBeDisabled()
  })

  it('un módulo que el plan no incluye no se puede activar', async () => {
    listar.mockResolvedValue(modulosDePrueba([], { comercial: { contratado: false } }))
    renderCon()

    const comercial = await tarjeta('Comercial')

    expect(within(comercial).getByText('Tu plan no incluye este módulo.')).toBeInTheDocument()
    expect(boton(comercial, 'Activar')).toBeDisabled()
  })

  it('si el servidor lo rechaza muestra su mensaje y deja la lista como estaba', async () => {
    cambiar.mockRejectedValue(new ApiError(409, 'Otra persona cambió los módulos al mismo tiempo.'))
    const contexto = renderCon()
    const comercial = await tarjeta('Comercial')

    fireEvent.click(boton(comercial, 'Activar'))

    expect(await screen.findByRole('alert')).toHaveTextContent('Otra persona cambió los módulos al mismo tiempo.')
    expect(within(comercial).getByText('Inactivo')).toBeInTheDocument()
    expect(boton(comercial, 'Activar')).toBeEnabled()
    expect(contexto.recargar).not.toHaveBeenCalled()
  })

  it('mientras guarda deshabilita los botones y un nuevo intento borra el aviso anterior', async () => {
    let terminar: (m: ReturnType<typeof modulosDePrueba>) => void = () => {}
    cambiar.mockReturnValue(new Promise((r) => (terminar = r)))
    renderCon()
    const comercial = await tarjeta('Comercial')

    fireEvent.click(boton(comercial, 'Activar'))

    expect(boton(comercial, 'Activar')).toBeDisabled()
    terminar(modulosDePrueba(['comercial']))
    expect(await screen.findByRole('status')).toHaveTextContent('Comercial quedó activo.')

    fireEvent.click(boton(comercial, 'Desactivar'))
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
  })

  it('un error que no es de la API se explica en general', async () => {
    cambiar.mockRejectedValue('sin red')
    renderCon()

    fireEvent.click(boton(await tarjeta('Comercial'), 'Activar'))

    expect(await screen.findByRole('alert')).toHaveTextContent('No se pudo completar la operación.')
  })

  it('si no puede cargar los módulos lo dice', async () => {
    listar.mockRejectedValue(new ApiError(403, 'No tienes permiso para realizar esta acción.'))
    renderCon()

    expect(await screen.findByRole('alert')).toHaveTextContent('No tienes permiso para realizar esta acción.')
    expect(screen.getByRole('heading', { name: 'Módulos' })).toBeInTheDocument()
  })

  it('al salir antes de que cargue, cancela la petición y no muestra el error', async () => {
    let rechazar: (e: unknown) => void = () => {}
    listar.mockImplementation(
      (signal?: AbortSignal) =>
        new Promise((_, r) => {
          rechazar = r
          expect(signal).toBeInstanceOf(AbortSignal)
        }),
    )
    const { unmount } = render(
      <ConContexto valor={contextoFalso(conSesion())}>
        <Modulos />
      </ConContexto>,
    )

    unmount()
    rechazar(new DOMException('cancelada', 'AbortError'))

    await waitFor(() => expect(listar.mock.calls[0][0]?.aborted).toBe(true))
  })
})
