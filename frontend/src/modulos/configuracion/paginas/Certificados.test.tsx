import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../../compartido/api/errores.ts'
import { obtenerCertificados } from '../../../compartido/certificados/api.ts'
import { ConContexto } from '../../../pruebas/ConContexto.tsx'
import { certificadoDePrueba } from '../../../pruebas/certificados.ts'
import { conSesion, contextoFalso } from '../../../pruebas/sesion.ts'
import { subirCertificado } from '../api.ts'
import Certificados from './Certificados.tsx'

vi.mock('../api.ts', () => ({ subirCertificado: vi.fn() }))
vi.mock('../../../compartido/certificados/api.ts', () => ({
  CONSULTA_DE_CERTIFICADOS: ['certificados'],
  obtenerCertificados: vi.fn(),
}))
const obtener = vi.mocked(obtenerCertificados)
const subir = vi.mocked(subirCertificado)

const CER = new File(['cer'], 'empresa.cer')
const KEY = new File(['key'], 'empresa.key')

const renderizar = () =>
  render(
    <ConContexto valor={contextoFalso(conSesion())}>
      <Certificados />
    </ConContexto>,
  )

const tarjeta = async (nombre: string) => within(await screen.findByRole('region', { name: nombre }))
type Tarjeta = Awaited<ReturnType<typeof tarjeta>>

const cer = (t: Tarjeta) => t.getByLabelText<HTMLInputElement>('Certificado (.cer)')
const key = (t: Tarjeta) => t.getByLabelText<HTMLInputElement>('Llave privada (.key)')
const contrasena = (t: Tarjeta) => t.getByLabelText<HTMLInputElement>('Contraseña de la llave privada')

function llenar(t: Tarjeta) {
  fireEvent.change(cer(t), { target: { files: [CER] } })
  fireEvent.change(key(t), { target: { files: [KEY] } })
  fireEvent.change(contrasena(t), { target: { value: 'secreta' } })
}
const enviar = (t: Tarjeta) => fireEvent.submit(t.getByRole('form'))

describe('Certificados (RF-NUC-07, RF-NUC-08)', () => {
  beforeEach(() => {
    obtener.mockReset().mockResolvedValue({ csd: null, eFirma: null })
    subir.mockReset()
  })

  it('mientras carga lo dice', () => {
    renderizar()

    expect(screen.getByRole('status')).toHaveTextContent('Cargando CSD y e.firma…')
  })

  it('si no se pudieron leer muestra el motivo', async () => {
    obtener.mockRejectedValue(new ApiError(403, 'No tienes permiso.'))
    renderizar()

    expect(await screen.findByRole('alert')).toHaveTextContent('No tienes permiso.')
    expect(screen.getByRole('heading', { name: 'CSD y e.firma' })).toBeInTheDocument()
  })

  it('sin certificados dice para qué hace falta cada uno', async () => {
    renderizar()

    const csd = await tarjeta('CSD')
    const eFirma = await tarjeta('e.firma')

    expect(csd.getByText('La empresa todavía no tiene CSD: hace falta para facturar.')).toBeInTheDocument()
    expect(csd.getByRole('button', { name: 'Guardar CSD' })).toBeEnabled()
    expect(
      eFirma.getByText('La empresa todavía no tiene e.firma: hace falta para descargar del SAT.'),
    ).toBeInTheDocument()
    expect(eFirma.getByRole('button', { name: 'Guardar e.firma' })).toBeEnabled()
  })

  it('muestra el número, el RFC y la vigencia del que está en uso, y solo avisa si hace falta', async () => {
    obtener.mockResolvedValue({
      csd: certificadoDePrueba(),
      eFirma: certificadoDePrueba({ numero: '30001000000500009999', estado: 'PorVencer', diasParaVencer: 1 }),
    })
    renderizar()

    const csd = await tarjeta('CSD')
    const eFirma = await tarjeta('e.firma')

    expect(csd.getAllByRole('definition').map((d) => d.textContent)).toEqual([
      '30001000000500003416',
      'ABC010101AB1',
      'Del 1 de marzo de 2025 al 1 de marzo de 2029',
    ])
    expect(csd.queryByText(/vence/)).not.toBeInTheDocument()
    expect(csd.getByRole('button', { name: 'Reemplazar CSD' })).toBeInTheDocument()
    expect(eFirma.getByText('30001000000500009999')).toBeInTheDocument()
    expect(eFirma.getByText(/^La e\.firma vence mañana\./)).toBeInTheDocument()
  })

  it.each([
    ['CSD', 'csd', 'CSD guardado.', 'e.firma'],
    ['e.firma', 'efirma', 'e.firma guardada.', 'CSD'],
  ])('al subir %s lo muestra, vacía el formulario y no toca el otro', async (nombre, tipo, mensaje, otro) => {
    let terminar: (c: ReturnType<typeof certificadoDePrueba>) => void = () => {}
    subir.mockReturnValue(new Promise((r) => (terminar = r)))
    renderizar()
    const t = await tarjeta(nombre)
    llenar(t)

    enviar(t)
    expect(await t.findByRole('button', { name: 'Comprobando…' })).toBeDisabled()
    expect(contrasena(t)).toHaveAttribute('readonly')
    terminar(certificadoDePrueba())

    expect(await t.findByRole('status')).toHaveTextContent(mensaje)
    expect(subir).toHaveBeenCalledExactlyOnceWith(tipo, CER, KEY, 'secreta')
    expect(t.getByText('30001000000500003416')).toBeInTheDocument()
    expect(t.getByRole('button', { name: `Reemplazar ${nombre}` })).toBeEnabled()
    expect(contrasena(t)).toHaveValue('')
    expect((await tarjeta(otro)).getByText(/todavía no tiene/)).toBeInTheDocument()
  })

  it('una contraseña incorrecta se dice arriba del botón y deja corregirla', async () => {
    subir.mockRejectedValueOnce(new ApiError(422, 'La contraseña no abre la llave privada.'))
    subir.mockResolvedValueOnce(certificadoDePrueba())
    renderizar()
    const t = await tarjeta('CSD')
    llenar(t)

    enviar(t)
    expect(await t.findByRole('alert')).toHaveTextContent('La contraseña no abre la llave privada.')
    expect(contrasena(t)).toHaveValue('secreta')
    expect(t.queryByRole('status')).not.toBeInTheDocument()
    enviar(t)

    expect(await t.findByRole('status')).toBeInTheDocument()
    expect(t.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('cada error del servidor va en su campo', async () => {
    subir.mockRejectedValue(
      new ApiError(400, 'Uno o más datos no son válidos.', {
        errors: { certificado: ['No es un .cer.'], llave: ['No es un .key.'], contrasena: ['Escríbela.'] },
      }),
    )
    renderizar()
    const t = await tarjeta('CSD')

    enviar(t)

    await waitFor(() => expect(cer(t)).toHaveAccessibleDescription('No es un .cer.'))
    expect(subir).toHaveBeenCalledWith('csd', undefined, undefined, '')
    expect(key(t)).toHaveAccessibleDescription('No es un .key.')
    expect(contrasena(t)).toHaveAccessibleDescription(
      'Escríbela. La que elegiste al generar los archivos, no la contraseña del portal del SAT.',
    )
    expect(t.queryByRole('alert')).not.toBeInTheDocument()
  })

  it('la contraseña no se ve ni se llena con la de ZURQEN', async () => {
    renderizar()
    const t = await tarjeta('CSD')

    expect(contrasena(t)).toHaveAttribute('type', 'password')
    expect(contrasena(t)).toHaveAttribute('autocomplete', 'new-password')
  })
})
