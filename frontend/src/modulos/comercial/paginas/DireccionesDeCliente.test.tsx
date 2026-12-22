import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../../compartido/api/errores.ts'
import { buscarClaveSat } from '../../../compartido/catalogos/api.ts'
import { ConContexto } from '../../../pruebas/ConContexto.tsx'
import { conSesion, contextoFalso } from '../../../pruebas/sesion.ts'
import {
  type Cliente,
  type DireccionDeCliente,
  agregarDireccionDeCliente,
  desactivarDireccionDeCliente,
  editarDireccionDeCliente,
  listarDireccionesDeCliente,
  predeterminarDireccionDeCliente,
} from '../api.ts'
import DireccionesDeCliente from './DireccionesDeCliente.tsx'

vi.mock('../api.ts', () => ({
  listarDireccionesDeCliente: vi.fn(),
  agregarDireccionDeCliente: vi.fn(),
  editarDireccionDeCliente: vi.fn(),
  predeterminarDireccionDeCliente: vi.fn(),
  desactivarDireccionDeCliente: vi.fn(),
}))
vi.mock('../../../compartido/catalogos/api.ts', () => ({ buscarClaveSat: vi.fn(), listarClavesSat: vi.fn() }))

const listar = vi.mocked(listarDireccionesDeCliente)
const agregar = vi.mocked(agregarDireccionDeCliente)
const editar = vi.mocked(editarDireccionDeCliente)
const predeterminar = vi.mocked(predeterminarDireccionDeCliente)
const desactivar = vi.mocked(desactivarDireccionDeCliente)

const JUAREZ = {
  calle: 'Av. Juárez',
  numeroExterior: '12',
  numeroInterior: null,
  colonia: 'Centro',
  codigoPostal: '64000',
  municipio: 'Monterrey',
  estado: 'Nuevo León',
}
const ACEROS: Cliente = {
  id: 'c1',
  nombre: 'Aceros Norte',
  datosFiscales: {
    rfc: 'ABC010101AB1',
    nombreFiscal: 'ACEROS DEL NORTE',
    regimenFiscal: '601',
    codigoPostal: '64000',
    usoCfdi: 'G03',
    domicilio: JUAREZ,
  },
  correo: null,
  telefono: null,
}
const BODEGA: DireccionDeCliente = {
  id: 'd1',
  nombre: 'Bodega Apodaca',
  direccion: { ...JUAREZ, calle: 'Carretera Miguel Alemán', numeroExterior: 'S/N', numeroInterior: 'Nave 3' },
  referencias: 'Junto a la gasolinera',
  recibe: 'Juan Pérez',
  telefono: '8112345678',
  paraEntrega: true,
  paraServicio: true,
  predeterminada: true,
}
const SITIO: DireccionDeCliente = {
  id: 'd2',
  nombre: 'Sitio de la obra',
  direccion: JUAREZ,
  referencias: null,
  recibe: null,
  telefono: null,
  paraEntrega: false,
  paraServicio: true,
  predeterminada: false,
}
const OFICINA: DireccionDeCliente = { ...SITIO, id: 'd3', nombre: 'Oficina', paraEntrega: true, paraServicio: false }
const DIRECCION = ['Calle', 'Número exterior', 'Número interior (opcional)', 'Colonia', 'Código postal', 'Municipio o alcaldía']
const OPCIONALES = ['Referencias (opcional)', 'Quién recibe (opcional)', 'Teléfono de quien recibe (opcional)']

/** Una promesa que termina cuando la prueba lo decide. */
function pendiente<T>() {
  let terminar: (valor: T) => void = () => {}
  let fallar: (error: unknown) => void = () => {}
  const promesa = new Promise<T>((r, f) => {
    terminar = r
    fallar = f
  })
  return { promesa, terminar: (valor: T) => terminar(valor), fallar: (e: unknown) => fallar(e) }
}

const boton = (nombre: string) => screen.getByRole('button', { name: nombre })
const campo = (etiqueta: string) => screen.getByLabelText<HTMLInputElement>(etiqueta)
const escribir = (etiqueta: string, value: string) => fireEvent.change(campo(etiqueta), { target: { value } })
const valores = (etiquetas: string[]) => etiquetas.map((e) => campo(e).value)
const tarjeta = (nombre: string) => screen.getByRole('listitem', { name: nombre })
const cancelarConEsc = () => fireEvent(screen.getByRole('dialog'), new Event('cancel', { cancelable: true }))

function montar(cliente = ACEROS, administra = true) {
  const onCerrar = vi.fn()
  render(
    <ConContexto valor={contextoFalso(conSesion())}>
      <DireccionesDeCliente cliente={cliente} administra={administra} onCerrar={onCerrar} />
    </ConContexto>,
  )
  return onCerrar
}

async function renderizar(...direcciones: DireccionDeCliente[]) {
  listar.mockResolvedValue(direcciones)
  const onCerrar = montar()
  if (direcciones.length > 0) await screen.findByRole('list')
  else await screen.findByText('Todavía no tiene direcciones de entrega o servicio.')
  return onCerrar
}

describe('Direcciones de un cliente (RF-COM-07)', () => {
  beforeEach(() => {
    for (const falsa of [listar, agregar, editar, predeterminar, desactivar]) falsa.mockReset()
    vi.mocked(buscarClaveSat).mockReset().mockResolvedValue(null)
  })

  it('mientras carga lo dice, y si falla da el motivo', async () => {
    const carga = pendiente<DireccionDeCliente[]>()
    listar.mockReturnValue(carga.promesa)
    montar()

    expect(screen.getByRole('dialog', { name: 'Direcciones de Aceros Norte' })).toBeInTheDocument()
    expect(screen.getByRole('status')).toHaveTextContent('Cargando direcciones…')
    carga.fallar(new ApiError(404, 'El cliente no existe.'))

    expect(await screen.findByRole('alert')).toHaveTextContent('El cliente no existe.')
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
    expect(screen.queryByText('Todavía no tiene direcciones de entrega o servicio.')).not.toBeInTheDocument()
    expect(listar).toHaveBeenCalledWith('c1', expect.anything())
  })

  it('muestra cada dirección con la predeterminada marcada', async () => {
    await renderizar(BODEGA, SITIO, OFICINA)

    expect(screen.getAllByRole('listitem').map((t) => t.getAttribute('aria-label'))).toEqual([
      'Bodega Apodaca',
      'Sitio de la obra',
      'Oficina',
    ])
    expect(tarjeta('Bodega Apodaca')).toHaveTextContent(
      'Bodega ApodacaPredeterminada' +
        'Carretera Miguel Alemán S/N int. Nave 3, Centro, C.P. 64000, Monterrey, Nuevo León' +
        'Entregas y servicios · Junto a la gasolinera · Recibe Juan Pérez · 8112345678',
    )
    expect(within(tarjeta('Bodega Apodaca')).getByText('Predeterminada')).toHaveClass('etiqueta')
    expect(within(tarjeta('Sitio de la obra')).queryByText('Predeterminada')).not.toBeInTheDocument()
    expect(within(tarjeta('Sitio de la obra')).getByText('Servicios')).toHaveClass('ayuda')
    expect(within(tarjeta('Oficina')).getByText('Entregas')).toHaveClass('ayuda')
    expect(screen.getByRole('dialog')).toHaveTextContent('pueden no ser su domicilio fiscal')
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
  })

  it('sin direcciones lo dice', async () => {
    listar.mockResolvedValue([])
    montar()

    expect(await screen.findByText('Todavía no tiene direcciones de entrega o servicio.')).toBeInTheDocument()
    expect(screen.queryByRole('list')).not.toBeInTheDocument()
  })

  it('quien solo las ve no las puede cambiar', async () => {
    listar.mockResolvedValue([BODEGA, SITIO])
    const onCerrar = montar(ACEROS, false)
    await screen.findByRole('list')

    expect(screen.getAllByRole('button').map((b) => b.textContent)).toEqual(['Cerrar'])
    fireEvent.click(boton('Cerrar'))
    expect(onCerrar).toHaveBeenCalledOnce()
  })

  it('agrega una dirección copiando el domicilio fiscal', async () => {
    const onCerrar = await renderizar()
    fireEvent.click(boton('Agregar dirección'))
    expect(screen.getByRole('dialog', { name: 'Agregar dirección' })).toBeInTheDocument()
    expect(screen.getByRole('form', { name: 'Agregar dirección' })).toBeInTheDocument()
    expect(screen.queryByText('Todavía no tiene direcciones de entrega o servicio.')).not.toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Agregar dirección' })).not.toBeInTheDocument()
    expect(valores(['Nombre', ...DIRECCION, ...OPCIONALES])).toEqual(Array(10).fill(''))
    expect(campo('Entregas')).toBeChecked()
    expect(campo('Servicios')).not.toBeChecked()
    expect(campo('Nombre')).toBeRequired()
    expect(campo('Nombre')).toHaveAccessibleDescription('Para reconocerla, como "Bodega Apodaca" u "Oficina matriz".')
    expect(OPCIONALES.map((e) => campo(e).required)).toEqual([false, false, false])

    fireEvent.click(boton('Usar el domicilio fiscal'))
    expect(valores(DIRECCION)).toEqual(['Av. Juárez', '12', '', 'Centro', '64000', 'Monterrey'])
    escribir('Nombre', 'Oficina matriz')
    escribir('Referencias (opcional)', 'Piso 3')
    fireEvent.click(campo('Servicios'))
    agregar.mockResolvedValue({ ...SITIO, nombre: 'Oficina matriz' })
    listar.mockResolvedValue([{ ...SITIO, nombre: 'Oficina matriz' }])
    fireEvent.click(boton('Guardar'))

    expect(await screen.findByRole('status')).toHaveTextContent('Oficina matriz quedó agregada.')
    expect(agregar).toHaveBeenCalledWith('c1', {
      nombre: 'Oficina matriz',
      direccion: {
        calle: 'Av. Juárez',
        numeroExterior: '12',
        numeroInterior: '',
        colonia: 'Centro',
        codigoPostal: '64000',
        municipio: 'Monterrey',
      },
      referencias: 'Piso 3',
      recibe: '',
      telefono: '',
      paraEntrega: true,
      paraServicio: true,
    })
    expect(editar).not.toHaveBeenCalled()
    expect(await screen.findByRole('listitem', { name: 'Oficina matriz' })).toBeInTheDocument()
    expect(screen.getByRole('dialog', { name: 'Direcciones de Aceros Norte' })).toBeInTheDocument()
    expect(onCerrar).not.toHaveBeenCalled()

    fireEvent.click(boton('Agregar dirección'))
    fireEvent.click(boton('Cancelar'))
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
    expect(screen.getByRole('dialog', { name: 'Direcciones de Aceros Norte' })).toBeInTheDocument()
  })

  it('sin domicilio fiscal no ofrece copiarlo', async () => {
    listar.mockResolvedValue([])
    montar({ ...ACEROS, datosFiscales: null })
    await screen.findByText('Todavía no tiene direcciones de entrega o servicio.')

    fireEvent.click(boton('Agregar dirección'))

    expect(screen.queryByRole('button', { name: 'Usar el domicilio fiscal' })).not.toBeInTheDocument()
  })

  it('edita con los datos actuales a la vista', async () => {
    await renderizar(BODEGA, SITIO)
    fireEvent.click(boton('Editar Sitio de la obra'))
    expect(screen.getByRole('dialog', { name: 'Editar Sitio de la obra' })).toBeInTheDocument()
    expect(screen.getByRole('form', { name: 'Editar Sitio de la obra' })).toBeInTheDocument()
    expect(screen.queryByRole('list')).not.toBeInTheDocument()
    expect(campo('Entregas')).not.toBeChecked()
    expect(campo('Servicios')).toBeChecked()
    fireEvent.click(boton('Cancelar'))

    fireEvent.click(boton('Editar Bodega Apodaca'))
    expect(valores(['Nombre', ...DIRECCION, ...OPCIONALES])).toEqual([
      'Bodega Apodaca',
      'Carretera Miguel Alemán',
      'S/N',
      'Nave 3',
      'Centro',
      '64000',
      'Monterrey',
      'Junto a la gasolinera',
      'Juan Pérez',
      '8112345678',
    ])
    expect(campo('Entregas')).toBeChecked()
    expect(campo('Servicios')).toBeChecked()
    editar.mockResolvedValue({ ...BODEGA, nombre: 'Bodega Norte' })
    escribir('Nombre', 'Bodega Norte')
    fireEvent.click(boton('Guardar'))

    expect(await screen.findByRole('status')).toHaveTextContent('Datos de Bodega Norte guardados.')
    expect(editar).toHaveBeenCalledWith('c1', 'd1', {
      nombre: 'Bodega Norte',
      direccion: {
        calle: 'Carretera Miguel Alemán',
        numeroExterior: 'S/N',
        numeroInterior: 'Nave 3',
        colonia: 'Centro',
        codigoPostal: '64000',
        municipio: 'Monterrey',
      },
      referencias: 'Junto a la gasolinera',
      recibe: 'Juan Pérez',
      telefono: '8112345678',
      paraEntrega: true,
      paraServicio: true,
    })
    expect(agregar).not.toHaveBeenCalled()
  })

  it('los errores del servidor van en su campo y no regresan a la lista', async () => {
    const onCerrar = await renderizar()
    const errors = {
      nombre: ['Nombre malo.'],
      'direccion.calle': ['Calle mala.'],
      'direccion.numeroExterior': ['Número malo.'],
      'direccion.numeroInterior': ['Interior malo.'],
      'direccion.colonia': ['Colonia mala.'],
      'direccion.codigoPostal': ['CP malo.'],
      'direccion.municipio': ['Municipio malo.'],
      referencias: ['Referencias malas.'],
      recibe: ['Recibe malo.'],
      telefono: ['Teléfono malo.'],
    }
    agregar.mockRejectedValueOnce(new ApiError(400, 'Revisa los datos.', { errors }))
    agregar.mockRejectedValueOnce(
      new ApiError(400, 'Revisa los datos.', { errors: { paraEntrega: ['Marca para qué es.'] } }),
    )
    agregar.mockRejectedValueOnce(new ApiError(404, 'El cliente no existe.'))
    const otra = pendiente<DireccionDeCliente>()
    agregar.mockReturnValueOnce(otra.promesa)
    fireEvent.click(boton('Agregar dirección'))
    // Lo obligatorio, para que el navegador deje enviarla.
    escribir('Nombre', 'Sitio de la obra')
    fireEvent.click(boton('Usar el domicilio fiscal'))

    fireEvent.click(boton('Guardar'))
    expect(await screen.findByText('Calle mala.')).toBeInTheDocument()
    const etiquetas = ['Nombre', ...DIRECCION, ...OPCIONALES]
    Object.values(errors).forEach(([mensaje], i) => {
      expect(campo(etiquetas[i])).toHaveAccessibleDescription(new RegExp(mensaje))
      expect(campo(etiquetas[i])).toBeInvalid()
    })
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()

    fireEvent.click(boton('Guardar'))
    expect(await screen.findByText('Marca para qué es.')).toHaveClass('error')
    expect(screen.getByRole('group', { name: 'Para qué es' })).toHaveAccessibleDescription('Marca para qué es.')

    fireEvent.click(boton('Guardar'))
    expect(await screen.findByRole('alert')).toHaveTextContent('El cliente no existe.')
    // Ya no se está guardando: Esc vuelve a cerrar.
    cancelarConEsc()
    expect(onCerrar).toHaveBeenCalledOnce()

    fireEvent.click(boton('Guardar'))
    expect(await screen.findByRole('button', { name: 'Guardando…' })).toBeDisabled()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(boton('Cancelar')).toBeDisabled()
    expect(campo('Nombre')).toHaveAttribute('readonly')
    expect(campo('Calle')).toHaveAttribute('readonly')
    expect(campo('Entregas')).toBeDisabled()
    expect(campo('Servicios')).toBeDisabled()
    expect(boton('Usar el domicilio fiscal')).toBeDisabled()
    cancelarConEsc()
    expect(onCerrar).toHaveBeenCalledOnce()
    expect(screen.getByRole('form', { name: 'Agregar dirección' })).toBeInTheDocument()
    otra.terminar(SITIO)
    expect(await screen.findByRole('status')).toHaveTextContent('Sitio de la obra quedó agregada.')
  })

  it('Esc cierra el diálogo cuando no se está guardando', async () => {
    const onCerrar = await renderizar(BODEGA)

    cancelarConEsc()

    expect(onCerrar).toHaveBeenCalledOnce()
  })

  it('cambia la predeterminada', async () => {
    const onCerrar = await renderizar(BODEGA, SITIO)
    expect(within(tarjeta('Bodega Apodaca')).queryByRole('button', { name: /predeterminada/ })).not.toBeInTheDocument()
    predeterminar.mockRejectedValueOnce(new ApiError(404, 'La dirección no existe.'))
    const cambio = pendiente<void>()
    predeterminar.mockReturnValueOnce(cambio.promesa)

    fireEvent.click(boton('Hacer predeterminada Sitio de la obra'))
    expect(await screen.findByRole('alert')).toHaveTextContent('La dirección no existe.')
    fireEvent.click(boton('Editar Bodega Apodaca'))
    fireEvent.click(boton('Cancelar'))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()

    listar.mockResolvedValue([{ ...SITIO, predeterminada: true }, { ...BODEGA, predeterminada: false }])
    fireEvent.click(boton('Hacer predeterminada Sitio de la obra'))
    await waitFor(() => expect(boton('Hacer predeterminada Sitio de la obra')).toBeDisabled())
    cancelarConEsc()
    expect(onCerrar).not.toHaveBeenCalled()
    cambio.terminar()

    expect(await screen.findByRole('status')).toHaveTextContent('Sitio de la obra es ahora la predeterminada.')
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    expect(predeterminar).toHaveBeenLastCalledWith('c1', 'd2')
    await waitFor(() => expect(within(tarjeta('Sitio de la obra')).getByText('Predeterminada')).toBeInTheDocument())

    fireEvent.click(boton('Editar Bodega Apodaca'))
    fireEvent.click(boton('Cancelar'))
    expect(screen.queryByRole('status')).not.toBeInTheDocument()
  })

  it('dar de baja pide confirmación', async () => {
    const onCerrar = await renderizar(BODEGA, SITIO)
    fireEvent.click(boton('Dar de baja Sitio de la obra'))
    expect(screen.getByRole('dialog', { name: 'Dar de baja Sitio de la obra' })).toHaveTextContent(
      'Los documentos que ya la usaron la conservan.',
    )
    expect(screen.getByRole('dialog')).not.toHaveTextContent('pasará a ser la predeterminada')
    fireEvent.click(boton('Cancelar'))
    expect(desactivar).not.toHaveBeenCalled()

    const baja = pendiente<void>()
    desactivar.mockRejectedValueOnce(new ApiError(404, 'La dirección no existe.')).mockReturnValueOnce(baja.promesa)
    fireEvent.click(boton('Dar de baja Bodega Apodaca'))
    expect(screen.getByRole('dialog')).toHaveTextContent(
      'La más antigua de las demás pasará a ser la predeterminada.',
    )
    fireEvent.click(boton('Sí, dar de baja'))
    expect(await screen.findByRole('alert')).toHaveTextContent('La dirección no existe.')
    fireEvent.click(boton('Cancelar'))
    fireEvent.click(boton('Dar de baja Bodega Apodaca'))
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()

    listar.mockResolvedValue([{ ...SITIO, predeterminada: true }])
    fireEvent.click(boton('Sí, dar de baja'))
    await waitFor(() => expect(boton('Sí, dar de baja')).toBeDisabled())
    expect(boton('Cancelar')).toBeDisabled()
    cancelarConEsc()
    expect(onCerrar).not.toHaveBeenCalled()
    baja.terminar()

    expect(await screen.findByRole('status')).toHaveTextContent('Bodega Apodaca quedó dada de baja.')
    expect(desactivar).toHaveBeenLastCalledWith('c1', 'd1')
    await waitFor(() => expect(screen.queryByRole('listitem', { name: 'Bodega Apodaca' })).not.toBeInTheDocument())
  })
})
