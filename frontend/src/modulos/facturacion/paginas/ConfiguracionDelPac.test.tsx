import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { MemoryRouter, Route, Routes } from 'react-router-dom'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../../compartido/api/errores.ts'
import { ConContexto } from '../../../pruebas/ConContexto.tsx'
import { conSesion, contextoFalso } from '../../../pruebas/sesion.ts'
import { type CuentaDePac, type Pac, guardarPac, obtenerPac, probarPac } from '../api.ts'
import Facturacion from './Facturacion.tsx'

vi.mock('../api.ts', () => ({ obtenerPac: vi.fn(), guardarPac: vi.fn(), probarPac: vi.fn() }))
const obtener = vi.mocked(obtenerPac)
const guardar = vi.mocked(guardarPac)
const probar = vi.mocked(probarPac)

const PROVEEDORES: Pac['proveedores'] = [
  { clave: 'Uno', nombre: 'PAC Uno', ambientes: ['Pruebas'], formasDeAcceso: ['Token', 'UsuarioYContrasena'], sella: false },
  { clave: 'Dos', nombre: 'PAC Dos', ambientes: ['Pruebas', 'Produccion'], formasDeAcceso: ['UsuarioYContrasena'], sella: true },
]
const CUENTA: CuentaDePac = {
  proveedor: 'Dos',
  ambiente: 'Produccion',
  acceso: 'UsuarioYContrasena',
  usuario: 'ana',
  pausa: null,
}

const montar = () =>
  render(
    <ConContexto valor={contextoFalso(conSesion({ permisos: ['ConfigurarPac'] }))}>
      <MemoryRouter initialEntries={['/facturacion']}>
        <Routes>
          <Route path="/facturacion/*" element={<Facturacion />} />
        </Routes>
      </MemoryRouter>
    </ConContexto>,
  )

const campo = (etiqueta: string) => screen.getByLabelText<HTMLInputElement>(etiqueta)
const escribir = (etiqueta: string, value: string) => fireEvent.change(campo(etiqueta), { target: { value } })
const boton = (nombre: string) => screen.getByRole<HTMLButtonElement>('button', { name: nombre })
const opciones = (etiqueta: string) => within(campo(etiqueta)).getAllByRole('option').map((o) => o.textContent)

describe('Facturación › PAC (RF-FAC-10)', () => {
  beforeEach(() => {
    obtener.mockReset().mockResolvedValue({ proveedores: PROVEEDORES, cuenta: null })
    guardar.mockReset().mockResolvedValue({ ...CUENTA, proveedor: 'Uno', ambiente: 'Pruebas', acceso: 'Token', usuario: null })
    probar.mockReset().mockResolvedValue(null)
  })

  it('si el PAC pone el sello, dice que el CSD se sube en su portal', async () => {
    montar()
    await screen.findByRole('form', { name: 'Cuenta del PAC' })
    expect(screen.queryByText(/pone el sello/)).not.toBeInTheDocument()

    escribir('PAC', 'Dos')
    expect(screen.getByText(/pone el sello/)).toHaveTextContent(
      'PAC Dos pone el sello de tus facturas: usa una cuenta con el mismo RFC de la empresa y, en su portal, completa ' +
        'el perfil fiscal, sube el CSD y agrega el código postal de cada sucursal como lugar de expedición. ZURQEN agrega ' +
        'ahí tus series: no las uses para nada más.',
    )
  })

  it('la primera vez propone el primero y guarda el token', async () => {
    montar()
    expect(screen.getByText('Cargando el PAC…')).toBeInTheDocument()

    expect(await screen.findByText('La empresa todavía no tiene PAC: hace falta para timbrar.')).toBeInTheDocument()
    expect([campo('PAC').value, campo('Ambiente').value, campo('Acceso').value]).toEqual(['Uno', 'Pruebas', 'Token'])
    expect(opciones('Ambiente')).toEqual(['Pruebas, sin validez fiscal'])
    expect(opciones('Acceso')).toEqual(['Token', 'Usuario y contraseña'])
    expect(screen.queryByLabelText('Usuario')).not.toBeInTheDocument()
    expect(campo('Token')).toBeRequired()
    expect(campo('Token').type).toBe('password')
    escribir('Token', 'tok')
    fireEvent.click(boton('Guardar PAC'))

    expect(await screen.findByRole('status')).toHaveTextContent('PAC guardado.')
    expect(guardar).toHaveBeenCalledExactlyOnceWith({
      proveedor: 'Uno',
      ambiente: 'Pruebas',
      acceso: 'Token',
      usuario: null,
      secreto: 'tok',
    })
    expect(campo('Token').value).toBe('')
    expect(campo('Token')).not.toBeRequired()
    expect(screen.queryByText(/todavía no tiene PAC/)).not.toBeInTheDocument()
  })

  it('al elegir otro PAC cambian sus ambientes y su acceso', async () => {
    montar()
    await screen.findByRole('form', { name: 'Cuenta del PAC' })
    escribir('PAC', 'Dos')

    expect(opciones('Ambiente')).toEqual(['Pruebas, sin validez fiscal', 'Producción'])
    expect([campo('Ambiente').value, campo('Acceso').value]).toEqual(['Pruebas', 'UsuarioYContrasena'])
    expect(campo('Usuario')).toBeRequired()
    expect(campo('Contraseña')).toHaveAccessibleDescription('De tu cuenta en el PAC, no de ZURQEN.')
    escribir('PAC', 'Uno')
    expect(campo('Acceso').value).toBe('Token')
  })

  it('con la misma cuenta la contraseña vacía conserva la guardada; con otra se exige', async () => {
    obtener.mockResolvedValue({ proveedores: PROVEEDORES, cuenta: CUENTA })
    montar()
    await screen.findByRole('form', { name: 'Cuenta del PAC' })

    expect([campo('PAC').value, campo('Ambiente').value, campo('Usuario').value]).toEqual(['Dos', 'Produccion', 'ana'])
    expect(campo('Contraseña')).not.toBeRequired()
    expect(campo('Contraseña')).toHaveAccessibleDescription('Déjalo vacío para conservar el guardado.')
    escribir('Usuario', 'beto')
    expect(campo('Contraseña')).toBeRequired()
    escribir('Usuario', ' ana ')
    expect(campo('Contraseña')).not.toBeRequired()
    escribir('Ambiente', 'Pruebas')
    expect(campo('Contraseña')).toBeRequired()
  })

  it('probar la conexión dice si las credenciales sirven, sin guardarlas', async () => {
    montar()
    await screen.findByRole('form', { name: 'Cuenta del PAC' })
    fireEvent.click(boton('Probar conexión'))
    expect(probar).not.toHaveBeenCalled()

    escribir('Token', 'tok')
    fireEvent.click(boton('Probar conexión'))
    expect(await screen.findByRole('status')).toHaveTextContent('PAC Uno aceptó las credenciales.')
    expect(probar).toHaveBeenCalledExactlyOnceWith(expect.objectContaining({ proveedor: 'Uno', secreto: 'tok' }))

    probar.mockResolvedValue('El PAC no reconoce las credenciales.')
    fireEvent.click(boton('Probar conexión'))
    expect(await screen.findByRole('alert')).toHaveTextContent('El PAC no reconoce las credenciales.')
    expect(guardar).not.toHaveBeenCalled()
    expect(campo('Token').value).toBe('tok')
  })

  it('mientras contesta no se puede volver a enviar', async () => {
    let terminar: (problema: null) => void = () => {}
    probar.mockReturnValue(new Promise((r) => (terminar = r)))
    montar()
    await screen.findByRole('form', { name: 'Cuenta del PAC' })
    escribir('Token', 'tok')
    fireEvent.click(boton('Probar conexión'))

    await waitFor(() => expect(boton('Probando…')).toBeDisabled())
    expect(boton('Guardar PAC')).toBeDisabled()
    terminar(null)
    await waitFor(() => expect(boton('Guardar PAC')).toBeEnabled())
  })

  it('los errores del servidor van en su campo o arriba de los botones', async () => {
    montar()
    await screen.findByRole('form', { name: 'Cuenta del PAC' })
    escribir('Token', 'tok')
    guardar.mockRejectedValueOnce(new ApiError(400, 'Revisa.', { errors: { secreto: ['No puede pasar de 4000 caracteres.'] } }))
    fireEvent.click(boton('Guardar PAC'))
    expect(await screen.findByText('No puede pasar de 4000 caracteres.')).toBeInTheDocument()
    expect(campo('Token')).toBeInvalid()
    expect(screen.queryByRole('alert')).not.toBeInTheDocument()

    guardar.mockRejectedValueOnce(new ApiError(409, 'Otra persona configuró el PAC.'))
    fireEvent.click(boton('Guardar PAC'))
    expect(await screen.findByRole('alert')).toHaveTextContent('Otra persona configuró el PAC.')
    expect(campo('Token').value).toBe('tok')
  })

  it('dice por qué está detenido el timbrado, y si el servidor no ofrece ninguno', async () => {
    obtener.mockResolvedValue({
      proveedores: [],
      cuenta: { ...CUENTA, pausa: { motivo: 'Sin timbres.', desde: new Date(2027, 0, 5, 10, 11).toISOString() } },
    })
    montar()

    expect(await screen.findByText(/^El timbrado está detenido desde el 5 ene 2027, 10:11.*: Sin timbres\. Al guardar/)).toBeInTheDocument()
    expect(screen.getByText('Este servidor todavía no ofrece ningún PAC.')).toBeInTheDocument()
    expect(screen.queryByRole('form')).not.toBeInTheDocument()
  })

  it('si ya no se ofrece el que tenía, propone el primero; y si falla la lectura, lo dice', async () => {
    obtener.mockResolvedValue({ proveedores: PROVEEDORES, cuenta: { ...CUENTA, proveedor: 'Retirado' } })
    const { unmount } = montar()
    await screen.findByRole('form', { name: 'Cuenta del PAC' })
    expect([campo('PAC').value, campo('Ambiente').value]).toEqual(['Uno', 'Pruebas'])
    unmount()

    obtener.mockRejectedValue(new ApiError(403, 'No tienes permiso.'))
    montar()
    expect(await screen.findByRole('alert')).toHaveTextContent('No tienes permiso.')
    expect(screen.queryByText('Cargando el PAC…')).not.toBeInTheDocument()
  })
})
