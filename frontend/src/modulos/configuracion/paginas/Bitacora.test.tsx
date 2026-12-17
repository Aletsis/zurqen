import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../../compartido/api/errores.ts'
import { type RegistroDeBitacora, listarBitacora, obtenerFiltrosDeBitacora } from '../api.ts'
import { formatearFecha } from '../bitacora.ts'
import Bitacora from './Bitacora.tsx'

vi.mock('../api.ts', () => ({
  listarBitacora: vi.fn(),
  obtenerFiltrosDeBitacora: vi.fn(),
}))

const listar = vi.mocked(listarBitacora)
const filtros = vi.mocked(obtenerFiltrosDeBitacora)

const registro = (cambios: Partial<RegistroDeBitacora> = {}): RegistroDeBitacora => ({
  id: 'r1',
  fecha: '2026-12-16T18:30:00Z',
  usuario: { id: 'u1', nombre: 'Ana López', correo: 'ana@empresa.mx' },
  personaAfectada: { id: 'u1', nombre: 'Ana López', correo: 'ana@empresa.mx' },
  origen: 'Web',
  accion: 'sesion.iniciada',
  entidad: 'usuario',
  entidadId: 'u1',
  antes: null,
  despues: { metodo: 'Autenticador' },
  ip: '203.0.113.7',
  ...cambios,
})

const RESTABLECIDO = registro({
  id: 'r2',
  fecha: '2026-12-16T19:00:00Z',
  accion: 'segundo-factor.restablecido',
  entidadId: 'u2',
  personaAfectada: { id: 'u2', nombre: 'Beto Ruiz', correo: 'beto@empresa.mx' },
  antes: { activo: true, codigosDeRecuperacionRestantes: 10 },
  despues: { activo: false, codigosDeRecuperacionRestantes: 0 },
})
const DE_CONSOLA = registro({
  id: 'r3',
  usuario: null,
  origen: 'Consola',
  accion: 'csd.cargado',
  antes: null,
  despues: null,
  ip: null,
})

const OPCIONES = {
  personas: [
    { id: 'u1', nombre: 'Ana López', correo: 'ana@empresa.mx' },
    { id: 'u2', nombre: 'Beto Ruiz', correo: 'beto@empresa.mx' },
  ],
  acciones: ['segundo-factor.restablecido', 'sesion.iniciada'],
}

const etiqueta = (r: RegistroDeBitacora, nombre: string) => `${nombre}, ${formatearFecha(r.fecha)}`
const registros = () => screen.findByRole('list', { name: 'Registros de la bitácora' })
const formulario = () => screen.getByRole('form', { name: 'Filtros de la bitácora' })
const elegir = (nombre: string, valor: string) =>
  fireEvent.change(within(formulario()).getByLabelText(nombre), { target: { value: valor } })
const boton = (nombre: string) => screen.getByRole('button', { name: nombre })

describe('Bitácora (RF-NUC-05)', () => {
  beforeEach(() => {
    listar.mockReset().mockResolvedValue({ elementos: [RESTABLECIDO, registro(), DE_CONSOLA], siguienteCursor: null })
    filtros.mockReset().mockResolvedValue(OPCIONES)
  })

  it('muestra los registros del más reciente al más antiguo con quién, cuándo e IP', async () => {
    render(<Bitacora />)
    const lista = await registros()

    expect(within(lista).getAllByRole('listitem').map((li) => li.getAttribute('aria-label'))).toEqual([
      etiqueta(RESTABLECIDO, 'Segundo factor restablecido'),
      etiqueta(registro(), 'Inicio de sesión'),
      etiqueta(DE_CONSOLA, 'csd.cargado'),
    ])
    const restablecido = within(lista).getByRole('listitem', { name: etiqueta(RESTABLECIDO, 'Segundo factor restablecido') })
    expect(within(restablecido).getByText('Ana López (ana@empresa.mx) · IP 203.0.113.7')).toBeInTheDocument()
    expect(within(restablecido).getByText('Sobre Beto Ruiz (beto@empresa.mx)')).toBeInTheDocument()
    expect(restablecido.querySelector('time')).toHaveAttribute('datetime', RESTABLECIDO.fecha)
    const antes = within(restablecido).getByRole('heading', { name: 'Antes' }).nextElementSibling
    expect(antes).toHaveTextContent('"activo": true')
    expect(antes).toHaveTextContent('"codigosDeRecuperacionRestantes": 10')
    const despues = within(restablecido).getByRole('heading', { name: 'Después' }).nextElementSibling
    expect(despues).toHaveTextContent('"activo": false')
    expect(within(restablecido).getByText('Ver el cambio')).toBeInTheDocument()
    // Sin detalle de sesión no queda ni la línea vacía.
    expect(restablecido.querySelector('.registro-sesion')).toBeNull()

    const inicio = within(lista).getByRole('listitem', { name: etiqueta(registro(), 'Inicio de sesión') })
    // Sobre sí misma no se repite el nombre: ni siquiera queda la línea vacía.
    expect(inicio.querySelector('.registro-sobre')).toBeNull()
    // Un inicio de sesión no cambia datos: dice cómo se entró en su línea, sin "Ver el cambio".
    expect(within(inicio).getByText('Con contraseña y código de la app')).toBeInTheDocument()
    expect(within(inicio).queryByText('Ver el cambio')).not.toBeInTheDocument()

    const consola = within(lista).getByRole('listitem', { name: etiqueta(DE_CONSOLA, 'csd.cargado') })
    expect(within(consola).getByText('Consola del servidor')).toBeInTheDocument()
    expect(within(consola).queryByText('Ver el cambio')).not.toBeInTheDocument()

    expect(listar).toHaveBeenCalledWith({}, undefined, expect.any(AbortSignal))
    expect(filtros).toHaveBeenCalledWith(expect.any(AbortSignal))
    expect(screen.queryByRole('button', { name: 'Cargar más' })).not.toBeInTheDocument()
  })

  it('ofrece las personas y las acciones de la empresa en los filtros', async () => {
    render(<Bitacora />)
    await registros()

    const opciones = (nombre: string) =>
      within(within(formulario()).getByLabelText(nombre)).getAllByRole('option').map((o) => o.textContent)
    expect(opciones('Persona')).toEqual(['Todas', 'Ana López (ana@empresa.mx)', 'Beto Ruiz (beto@empresa.mx)'])
    expect(opciones('Acción')).toEqual(['Todas', 'Segundo factor restablecido', 'Inicio de sesión'])
  })

  it('un cambio con solo el antes o solo el después también se puede abrir', async () => {
    const soloAntes = registro({ id: 'r4', accion: 'usuario.desactivado', antes: { activo: true }, despues: null })
    const soloDespues = registro({ id: 'r5', accion: 'usuario.creado', antes: null, despues: { activo: true } })
    listar.mockResolvedValue({ elementos: [soloAntes, soloDespues], siguienteCursor: null })
    render(<Bitacora />)
    const [desactivado, creado] = within(await registros()).getAllByRole('listitem')

    expect(within(desactivado).getByText('Ver el cambio')).toBeInTheDocument()
    expect(within(desactivado).getByRole('heading', { name: 'Antes' }).nextElementSibling).toHaveTextContent(
      '"activo": true',
    )
    expect(within(desactivado).getByRole('heading', { name: 'Después' }).nextElementSibling).toHaveTextContent('Nada')
    expect(within(creado).getByRole('heading', { name: 'Antes' }).nextElementSibling).toHaveTextContent('Nada')
  })

  it('un bloqueo de cuenta dice por qué y hasta cuándo, sin "Ver el cambio"', async () => {
    const hasta = '2026-12-17T00:40:26Z'
    const bloqueo = registro({
      id: 'r6',
      accion: 'sesion.cuenta-bloqueada',
      despues: { motivo: 'Contrasena', bloqueadaHasta: hasta },
    })
    listar.mockResolvedValue({ elementos: [bloqueo], siguienteCursor: null })
    render(<Bitacora />)
    const item = within(await registros()).getByRole('listitem')

    expect(within(item).getByText(`Por contraseñas incorrectas, hasta el ${formatearFecha(hasta)}`)).toBeInTheDocument()
    expect(within(item).queryByText('Ver el cambio')).not.toBeInTheDocument()
  })

  it('sin registros lo dice', async () => {
    listar.mockResolvedValue({ elementos: [], siguienteCursor: null })
    render(<Bitacora />)

    expect(await screen.findByText('La bitácora aún no tiene registros.')).toBeInTheDocument()
    expect(screen.queryByRole('list')).not.toBeInTheDocument()
  })

  it('muestra el mensaje si no se pudo cargar', async () => {
    listar.mockRejectedValue(new ApiError(403, 'No tienes permiso para realizar esta acción.'))
    render(<Bitacora />)

    expect(await screen.findByRole('alert')).toHaveTextContent('No tienes permiso para realizar esta acción.')
    expect(screen.getByRole('heading', { name: 'Bitácora' })).toBeInTheDocument()
  })

  it('una falla que no es de la API muestra un mensaje genérico', async () => {
    filtros.mockRejectedValue('sin red')
    render(<Bitacora />)

    expect(await screen.findByRole('alert')).toHaveTextContent('No se pudo completar la operación.')
  })

  it('mientras carga lo dice, y al salir cancela la carga sin mostrar error', async () => {
    let rechazar: (e: unknown) => void = () => {}
    listar.mockReturnValue(new Promise((_, r) => (rechazar = r)))
    const { unmount } = render(<Bitacora />)

    expect(screen.getByRole('status')).toHaveTextContent('Cargando la bitácora…')
    const signal = listar.mock.calls[0][2]!
    unmount()
    expect(signal.aborted).toBe(true)
    rechazar(new DOMException('Cancelada', 'AbortError'))
    await Promise.resolve()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
  })

  describe('filtros', () => {
    it('filtra por persona, acción y días completos', async () => {
      render(<Bitacora />)
      await registros()
      listar.mockResolvedValue({ elementos: [RESTABLECIDO], siguienteCursor: null })

      elegir('Persona', 'u1')
      elegir('Acción', 'segundo-factor.restablecido')
      elegir('Desde el día', '2026-12-01')
      elegir('Hasta el día', '2026-12-16')
      fireEvent.click(boton('Filtrar'))

      await waitFor(() => expect(within(screen.getByRole('list')).getAllByRole('listitem')).toHaveLength(1))
      expect(listar).toHaveBeenLastCalledWith(
        {
          usuario: 'u1',
          accion: 'segundo-factor.restablecido',
          desde: new Date(2026, 11, 1).toISOString(),
          hasta: new Date(2026, 11, 17).toISOString(),
        },
        undefined,
      )
    })

    it('sin resultados lo dice, y sin filtros dice que la bitácora está vacía', async () => {
      render(<Bitacora />)
      await registros()
      listar.mockResolvedValue({ elementos: [], siguienteCursor: null })

      elegir('Persona', 'u1')
      elegir('Acción', 'sesion.iniciada')
      elegir('Desde el día', '2026-12-01')
      elegir('Hasta el día', '2026-12-02')
      fireEvent.click(boton('Filtrar'))
      expect(await screen.findByText('No hay registros con estos filtros.')).toBeInTheDocument()

      fireEvent.click(boton('Quitar filtros'))
      expect(await screen.findByText('La bitácora aún no tiene registros.')).toBeInTheDocument()
    })

    it('filtrar sin elegir nada cuenta como sin filtros', async () => {
      render(<Bitacora />)
      await registros()
      listar.mockResolvedValue({ elementos: [], siguienteCursor: null })

      fireEvent.click(boton('Filtrar'))

      expect(await screen.findByText('La bitácora aún no tiene registros.')).toBeInTheDocument()
    })

    it('filtrar no recarga la página', async () => {
      render(<Bitacora />)
      await registros()

      expect(fireEvent.submit(formulario())).toBe(false)
      await waitFor(() => expect(listar).toHaveBeenCalledTimes(2))
    })

    it('mientras busca deshabilita el formulario', async () => {
      render(<Bitacora />)
      await registros()
      let resolver: (v: { elementos: RegistroDeBitacora[]; siguienteCursor: null }) => void = () => {}
      listar.mockReturnValue(new Promise((r) => (resolver = r)))

      fireEvent.click(boton('Filtrar'))

      expect(boton('Buscando…')).toBeDisabled()
      expect(boton('Quitar filtros')).toBeDisabled()
      expect(within(formulario()).getByLabelText('Persona')).toBeDisabled()
      expect(within(formulario()).getByLabelText('Desde el día')).toBeDisabled()
      resolver({ elementos: [], siguienteCursor: null })
      expect(await screen.findByRole('button', { name: 'Filtrar' })).toBeEnabled()
    })

    it('fechas al revés muestran el error en el campo y conservan la lista', async () => {
      render(<Bitacora />)
      await registros()
      listar.mockRejectedValue(
        new ApiError(400, 'Hay datos inválidos.', {
          errors: { hasta: ['La fecha final debe ser posterior a la inicial.'] },
        }),
      )

      elegir('Desde el día', '2026-12-16')
      elegir('Hasta el día', '2026-12-01')
      fireEvent.click(boton('Filtrar'))

      const hasta = within(formulario()).getByLabelText('Hasta el día')
      await waitFor(() => expect(hasta).toHaveAttribute('aria-invalid', 'true'))
      expect(hasta).toHaveAccessibleDescription('La fecha final debe ser posterior a la inicial.')
      expect(within(formulario()).getByLabelText('Desde el día')).not.toHaveAttribute('aria-invalid')
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
      expect(within(screen.getByRole('list')).getAllByRole('listitem')).toHaveLength(3)

      listar.mockResolvedValue({ elementos: [], siguienteCursor: null })
      elegir('Hasta el día', '2026-12-31')
      fireEvent.click(boton('Filtrar'))
      await waitFor(() => expect(hasta).not.toHaveAttribute('aria-invalid'))
    })

    it('un error en la fecha inicial se muestra en su campo, no como error general', async () => {
      render(<Bitacora />)
      await registros()
      listar.mockRejectedValue(
        new ApiError(400, 'Hay datos inválidos.', { errors: { desde: ['Fecha inválida.', 'Usa otro día.'] } }),
      )

      fireEvent.click(boton('Filtrar'))

      const desde = within(formulario()).getByLabelText('Desde el día')
      await waitFor(() => expect(desde).toHaveAttribute('aria-invalid', 'true'))
      expect(desde).toHaveAccessibleDescription('Fecha inválida. Usa otro día.')
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    })

    it('un error de otro campo se muestra como error general', async () => {
      render(<Bitacora />)
      await registros()
      listar.mockRejectedValue(
        new ApiError(400, 'Hay datos inválidos.', {
          errors: { cursor: ['Cursor inválido.'], limite: ['Límite fuera de rango.'] },
        }),
      )

      fireEvent.click(boton('Filtrar'))

      expect((await screen.findByRole('alert')).textContent).toBe('Cursor inválido. Límite fuera de rango.')
    })

    it('una falla al filtrar se muestra y se borra al volver a intentar', async () => {
      render(<Bitacora />)
      await registros()
      listar.mockRejectedValueOnce(new ApiError(500, 'Falló el servidor.'))

      fireEvent.click(boton('Filtrar'))
      expect(await screen.findByRole('alert')).toHaveTextContent('Falló el servidor.')

      fireEvent.click(boton('Filtrar'))
      await waitFor(() => expect(screen.queryByRole('alert')).not.toBeInTheDocument())
    })

    it('quitar filtros vacía el formulario y vuelve a leer todo', async () => {
      render(<Bitacora />)
      await registros()
      elegir('Persona', 'u2')
      elegir('Desde el día', '2026-12-01')
      fireEvent.click(boton('Filtrar'))
      await waitFor(() => expect(listar).toHaveBeenCalledTimes(2))

      fireEvent.click(boton('Quitar filtros'))

      await waitFor(() => expect(listar).toHaveBeenLastCalledWith({}, undefined))
      expect(within(formulario()).getByLabelText('Persona')).toHaveValue('')
      expect(within(formulario()).getByLabelText('Desde el día')).toHaveValue('')
    })
  })

  describe('paginación', () => {
    it('carga la página siguiente con los mismos filtros al final de la lista', async () => {
      listar.mockResolvedValue({ elementos: [RESTABLECIDO], siguienteCursor: 'c1' })
      render(<Bitacora />)
      await registros()
      elegir('Persona', 'u1')
      fireEvent.click(boton('Filtrar'))
      await waitFor(() => expect(listar).toHaveBeenCalledTimes(2))
      listar.mockResolvedValue({ elementos: [registro()], siguienteCursor: null })

      fireEvent.click(await screen.findByRole('button', { name: 'Cargar más' }))

      await waitFor(() => expect(within(screen.getByRole('list')).getAllByRole('listitem')).toHaveLength(2))
      expect(listar).toHaveBeenLastCalledWith(
        { usuario: 'u1', accion: undefined, desde: undefined, hasta: undefined },
        'c1',
      )
      expect(screen.queryByRole('button', { name: 'Cargar más' })).not.toBeInTheDocument()
    })
  })
})
