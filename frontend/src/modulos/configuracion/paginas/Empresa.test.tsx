import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../../compartido/api/errores.ts'
import { type ClaveSat, buscarClaveSat, listarClavesSat } from '../../../compartido/catalogos/api.ts'
import type { EstadoDeSesion } from '../../../compartido/sesion/contexto.ts'
import { ConContexto } from '../../../pruebas/ConContexto.tsx'
import { JUAREZ, JUAREZ_CAPTURADA } from '../../../pruebas/direcciones.ts'
import { conSesion, contextoFalso } from '../../../pruebas/sesion.ts'
import {
  type Empresa as DatosDeEmpresa,
  cambiarDatosFiscales,
  cambiarLogotipo,
  obtenerEmpresa,
} from '../api.ts'
import Empresa from './Empresa.tsx'

vi.mock('../api.ts', () => ({
  obtenerEmpresa: vi.fn(),
  cambiarDatosFiscales: vi.fn(),
  cambiarLogotipo: vi.fn(),
  urlDelLogotipo: (version: string) => `/logotipo?v=${version}`,
}))
vi.mock('../../../compartido/catalogos/api.ts', () => ({ listarClavesSat: vi.fn(), buscarClaveSat: vi.fn() }))

const obtener = vi.mocked(obtenerEmpresa)
const cambiar = vi.mocked(cambiarDatosFiscales)
const subir = vi.mocked(cambiarLogotipo)
const buscarClave = vi.mocked(buscarClaveSat)

const clave = (c: string, descripcion: string, fisica: boolean, moral: boolean): ClaveSat => ({
  clave: c,
  descripcion,
  vigenteDesde: '2022-01-01',
  vigenteHasta: null,
  atributos: { fisica: String(fisica), moral: String(moral) },
})

const REGIMENES = [
  clave('601', 'General de Ley Personas Morales', false, true),
  clave('612', 'Personas Físicas con Actividades Empresariales', true, false),
  clave('626', 'Régimen Simplificado de Confianza', true, true),
]

const EMPRESA: DatosDeEmpresa = {
  rfc: 'ABC010101AB1',
  razonSocial: 'ABC COMERCIAL',
  regimenFiscal: '601',
  codigoPostal: '64000',
  domicilio: JUAREZ,
  sinRetencionDeIsr: false,
  estimuloFronterizo: 'Ninguno',
  logotipo: null,
}
const CON_LOGOTIPO: DatosDeEmpresa = {
  ...EMPRESA,
  logotipo: { version: 'v1', tipoDeContenido: 'image/png', bytes: 100 },
}

const region = (nombre: string) => screen.getByRole('region', { name: nombre })
const boton = (nombre: string) => screen.getByRole('button', { name: nombre })

async function renderizar(estado: EstadoDeSesion = conSesion()) {
  const contexto = contextoFalso(estado)
  render(
    <ConContexto valor={contexto}>
      <Empresa />
    </ConContexto>,
  )
  await screen.findByRole('region', { name: 'Datos fiscales' })
  return contexto
}

describe('Empresa', () => {
  beforeEach(() => {
    obtener.mockReset().mockResolvedValue(EMPRESA)
    cambiar.mockReset()
    subir.mockReset()
    vi.mocked(listarClavesSat).mockReset().mockResolvedValue(REGIMENES)
    buscarClave.mockReset().mockResolvedValue(clave('64000', 'Nuevo León', false, false))
  })

  it('mientras carga lo dice', () => {
    render(
      <ConContexto valor={contextoFalso(conSesion())}>
        <Empresa />
      </ConContexto>,
    )

    expect(screen.getByRole('status')).toHaveTextContent('Cargando datos de la empresa…')
  })

  it('si no se pudieron leer muestra el motivo', async () => {
    obtener.mockRejectedValue(new ApiError(403, 'No tienes permiso.'))
    render(
      <ConContexto valor={contextoFalso(conSesion())}>
        <Empresa />
      </ConContexto>,
    )

    expect(await screen.findByRole('alert')).toHaveTextContent('No tienes permiso.')
    expect(screen.getByRole('heading', { name: 'Datos fiscales y logotipo' })).toBeInTheDocument()
  })

  describe('datos fiscales (RF-NUC-06)', () => {
    const rfc = () => screen.getByLabelText<HTMLInputElement>('RFC')
    const nombre = () => screen.getByLabelText<HTMLInputElement>('Nombre o razón social')
    const regimen = () => screen.getByLabelText<HTMLSelectElement>('Régimen fiscal')
    const cp = () => screen.getByLabelText<HTMLInputElement>('Código postal')
    const escribir = (campo: HTMLElement, value: string) => fireEvent.change(campo, { target: { value } })
    const regimenes = () => [...regimen().options].map((o) => o.textContent)
    const enviar = () => fireEvent.click(boton('Guardar datos fiscales'))

    it('muestra los datos guardados, el tipo de persona y el estado del código postal', async () => {
      await renderizar()
      await waitFor(() => expect(cp()).toHaveAccessibleDescription('Nuevo León'))

      expect(rfc()).toHaveValue('ABC010101AB1')
      expect(rfc()).toHaveAccessibleDescription('Persona moral')
      expect(nombre()).toHaveValue('ABC COMERCIAL')
      expect(nombre()).toHaveAccessibleDescription('Exactamente como aparece en la constancia de situación fiscal.')
      expect(regimen()).toHaveValue('601')
      expect(regimenes()).toEqual([
        '601 · General de Ley Personas Morales',
        '626 · Régimen Simplificado de Confianza',
      ])
      expect(buscarClave).toHaveBeenCalledWith('CodigoPostal', '64000', expect.anything())
      expect(screen.queryByRole('status')).not.toBeInTheDocument()
    })

    it('muestra el domicilio fiscal guardado', async () => {
      await renderizar()

      const campos = ['Calle', 'Número exterior', 'Número interior (opcional)', 'Colonia', 'Municipio o alcaldía']
      expect(campos.map((c) => screen.getByLabelText<HTMLInputElement>(c).value)).toEqual([
        'Av. Juárez',
        '12',
        '',
        'Centro',
        'Monterrey',
      ])
      expect(screen.queryByText(/Falta completarlo/)).not.toBeInTheDocument()
    })

    it('si la empresa solo tiene su código postal, lo conserva y pide completar el domicilio', async () => {
      obtener.mockResolvedValue({ ...EMPRESA, domicilio: null })
      await renderizar()

      expect(cp()).toHaveValue('64000')
      expect(screen.getByLabelText('Calle')).toHaveValue('')
      expect(screen.getByLabelText('Calle')).toBeRequired()
      expect(screen.getByRole('group', { name: 'Domicilio fiscal' })).toHaveTextContent(
        'Falta completarlo: cópialo de tu constancia de situación fiscal.',
      )
    })

    it('al cambiar el RFC ofrece los regímenes de ese tipo de persona y conserva el elegido', async () => {
      await renderizar()
      await waitFor(() => expect(regimenes()).toHaveLength(2))

      escribir(rfc(), 'ABCD010101AB1')

      expect(rfc()).toHaveAccessibleDescription('Persona física')
      expect(regimenes().map((t) => t?.slice(0, 3))).toEqual(['601', '612', '626'])
      expect(regimen()).toHaveValue('601')
      escribir(regimen(), '612')
      expect(regimenes().map((t) => t?.slice(0, 3))).toEqual(['612', '626'])
    })

    it('con el RFC a medias no supone el tipo de persona', async () => {
      await renderizar()
      await waitFor(() => expect(regimenes()).toHaveLength(2))

      escribir(rfc(), 'ABC')

      expect(rfc()).not.toHaveAccessibleDescription()
      expect(regimenes()).toHaveLength(3)
    })

    it('avisa si el nombre lleva el tipo de sociedad', async () => {
      await renderizar()

      escribir(nombre(), 'ABC S.A. de C.V.')

      expect(nombre()).toHaveAccessibleDescription(/en el CFDI 4\.0 el nombre va sin el tipo de sociedad/)
    })

    it('solo busca el código postal completo y dice si no está vigente', async () => {
      buscarClave.mockImplementation(async (_, c) => (c === '64000' ? REGIMENES[0] : null))
      await renderizar()

      escribir(cp(), '9999')
      expect(cp()).not.toHaveAccessibleDescription()
      escribir(cp(), '99999')

      await waitFor(() => expect(cp()).toHaveAccessibleDescription('No está vigente en el catálogo del SAT.'))
      expect(buscarClave.mock.calls.map(([, c]) => c)).toEqual(['64000', '99999'])
    })

    it('indica el estímulo fronterizo que permite facturar con IVA de 8 % (RF-FIS-05)', async () => {
      cambiar.mockResolvedValue({ ...EMPRESA, estimuloFronterizo: 'Norte' })
      await renderizar()
      const estimulo = screen.getByLabelText<HTMLSelectElement>('Estímulo de IVA en la frontera')
      expect([...estimulo.options].map((o) => o.text)).toEqual([
        'No tiene',
        'Frontera norte',
        'Frontera sur',
        'Frontera norte y sur',
      ])
      expect(estimulo).toHaveValue('Ninguno')
      expect(estimulo).toHaveAccessibleDescription(/^Hace falta para facturar con IVA de 8 %\./)

      escribir(estimulo, 'Norte')
      enviar()
      expect(await screen.findByText('Datos fiscales guardados.')).toBeInTheDocument()
      expect(cambiar).toHaveBeenCalledWith(expect.objectContaining({ estimuloFronterizo: 'Norte' }))
      expect(estimulo).toHaveValue('Norte')
    })

    describe('sin retención de ISR (RF-FIS-03)', () => {
      const MARCA = 'El SAT no obliga a que me retengan ISR'
      const marca = () => screen.queryByLabelText<HTMLInputElement>(MARCA)
      const ANA: DatosDeEmpresa = { ...EMPRESA, rfc: 'XYZW850630AB1', regimenFiscal: '626' }

      it('solo se pregunta a una persona física en RESICO', async () => {
        await renderizar()
        await waitFor(() => expect(regimenes()).toHaveLength(2))
        escribir(regimen(), '626')
        expect(marca()).not.toBeInTheDocument()

        escribir(rfc(), 'XYZW850630AB1')
        expect(marca()).not.toBeChecked()
        expect(marca()).toHaveAccessibleDescription(/^Márcalo solo si el SAT te lo confirmó\./)

        escribir(regimen(), '612')
        expect(marca()).not.toBeInTheDocument()
      })

      it('se guarda marcada', async () => {
        obtener.mockResolvedValue(ANA)
        cambiar.mockResolvedValue({ ...ANA, sinRetencionDeIsr: true })
        await renderizar()
        fireEvent.click(marca()!)
        enviar()

        expect(await screen.findByText('Datos fiscales guardados.')).toBeInTheDocument()
        expect(cambiar).toHaveBeenCalledWith(expect.objectContaining({ sinRetencionDeIsr: true }))
        expect(marca()).toBeChecked()
      })

      it('al dejar RESICO se manda sin marcar', async () => {
        obtener.mockResolvedValue({ ...ANA, sinRetencionDeIsr: true })
        cambiar.mockResolvedValue({ ...ANA, regimenFiscal: '612' })
        await renderizar()
        await waitFor(() => expect(regimenes()).toHaveLength(2))
        expect(marca()).toBeChecked()
        escribir(regimen(), '612')
        enviar()

        await waitFor(() => expect(cambiar).toHaveBeenCalledWith(expect.objectContaining({ sinRetencionDeIsr: false })))
      })
    })

    it('guarda, muestra lo que quedó y vuelve a leer la sesión', async () => {
      cambiar.mockResolvedValue({ ...EMPRESA, rfc: 'XYZ010101AB1', razonSocial: 'XYZ' })
      const { recargar } = await renderizar()
      escribir(rfc(), 'xyz010101ab1')
      escribir(nombre(), ' XYZ ')
      escribir(regimen(), '626')
      escribir(cp(), '06600')
      escribir(screen.getByLabelText('Calle'), 'Hidalgo')

      enviar()

      expect(await screen.findByText('Datos fiscales guardados.')).toBeInTheDocument()
      expect(cambiar).toHaveBeenCalledWith({
        rfc: 'xyz010101ab1',
        razonSocial: ' XYZ ',
        regimenFiscal: '626',
        domicilio: { ...JUAREZ_CAPTURADA, calle: 'Hidalgo', codigoPostal: '06600' },
        sinRetencionDeIsr: false,
        estimuloFronterizo: 'Ninguno',
      })
      expect(rfc()).toHaveValue('XYZ010101AB1')
      expect(nombre()).toHaveValue('XYZ')
      await waitFor(() => expect(recargar).toHaveBeenCalled())

      escribir(nombre(), 'OTRO')
      expect(screen.queryByText('Datos fiscales guardados.')).not.toBeInTheDocument()
    })

    it('si la sesión no se puede releer, los datos igual quedaron guardados', async () => {
      cambiar.mockResolvedValue(EMPRESA)
      const { recargar } = await renderizar()
      vi.mocked(recargar).mockRejectedValue(new Error('Sin red.'))

      enviar()

      await waitFor(() => expect(recargar).toHaveBeenCalled())
      expect(await screen.findByText('Datos fiscales guardados.')).toBeInTheDocument()
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
    })

    it('los errores del servidor van en su campo y se quitan al guardar bien', async () => {
      cambiar.mockRejectedValueOnce(
        new ApiError(400, 'Revisa los datos.', {
          errors: {
            rfc: ['El RFC no es válido.'],
            razonSocial: ['El nombre es muy largo.'],
            regimenFiscal: ['El régimen no aplica.'],
            'domicilio.calle': ['La calle es muy larga.'],
            'domicilio.codigoPostal': ['El código postal no está vigente.'],
          },
        }),
      )
      cambiar.mockResolvedValueOnce(EMPRESA)
      const { recargar } = await renderizar()

      enviar()

      await waitFor(() => expect(rfc()).toHaveAccessibleDescription('El RFC no es válido. Persona moral'))
      expect(rfc()).toHaveAttribute('aria-invalid', 'true')
      expect(rfc()).toHaveFocus()
      expect(regimen()).toHaveAccessibleDescription('El régimen no aplica.')
      expect(nombre()).toHaveAccessibleDescription(/^El nombre es muy largo\./)
      expect(cp()).toHaveAccessibleDescription(/^El código postal no está vigente\./)
      expect(screen.getByLabelText('Calle')).toHaveAccessibleDescription('La calle es muy larga.')
      expect(screen.queryByRole('alert')).not.toBeInTheDocument()
      expect(recargar).not.toHaveBeenCalled()

      enviar()
      expect(await screen.findByText('Datos fiscales guardados.')).toBeInTheDocument()
      expect(rfc()).not.toHaveAttribute('aria-invalid')
    })

    it('un error que no es de un campo se muestra arriba del botón', async () => {
      cambiar.mockRejectedValue(new ApiError(409, 'Ya hay otra empresa registrada con el RFC ABC010101AB1.'))
      await renderizar()

      enviar()

      expect(await screen.findByRole('alert')).toHaveTextContent('Ya hay otra empresa registrada')
      expect(boton('Guardar datos fiscales')).toBeEnabled()
    })

    it('mientras guarda no deja enviar dos veces', async () => {
      let terminar: (empresa: DatosDeEmpresa) => void = () => {}
      cambiar.mockReturnValue(new Promise((r) => (terminar = r)))
      await renderizar()

      enviar()

      expect(await screen.findByRole('button', { name: 'Guardando…' })).toBeDisabled()
      terminar(EMPRESA)
      await waitFor(() => expect(boton('Guardar datos fiscales')).toBeEnabled())
    })
  })

  describe('logotipo (RF-NUC-10)', () => {
    const png = new File(['png'], 'logo.png', { type: 'image/png' })
    const elegir = (etiqueta: string, archivo?: File) =>
      fireEvent.change(screen.getByLabelText(etiqueta), { target: { files: archivo ? [archivo] : [] } })

    beforeEach(() => {
      URL.createObjectURL = vi.fn(() => 'blob:vista')
      URL.revokeObjectURL = vi.fn()
    })

    it('si el archivo no es de verdad una imagen, lo dice y no deja guardarlo', async () => {
      await renderizar()
      elegir('Elegir logotipo', png)

      fireEvent.error(screen.getByRole('img', { name: 'Vista previa del logotipo nuevo' }))

      expect(screen.getByLabelText('Elegir logotipo')).toHaveAccessibleDescription(
        expect.stringContaining('El logotipo debe ser una imagen PNG o JPEG.'),
      )
      expect(screen.queryByRole('img')).not.toBeInTheDocument()
      expect(screen.queryByRole('button', { name: 'Guardar logotipo' })).not.toBeInTheDocument()
    })

    it('se ve antes de guardarlo y después queda el guardado', async () => {
      subir.mockResolvedValue(CON_LOGOTIPO)
      await renderizar()
      expect(screen.getByText('La empresa todavía no tiene logotipo.')).toBeInTheDocument()

      elegir('Elegir logotipo', png)

      expect(screen.getByRole('img', { name: 'Vista previa del logotipo nuevo' })).toHaveAttribute('src', 'blob:vista')
      expect(subir).not.toHaveBeenCalled()
      fireEvent.click(boton('Guardar logotipo'))

      expect(await screen.findByRole('img', { name: 'Logotipo de la empresa' })).toHaveAttribute('src', '/logotipo?v=v1')
      expect(subir.mock.calls[0][0]).toBe(png)
      expect(within(region('Logotipo')).getByRole('status')).toHaveTextContent('Logotipo guardado.')
      expect(screen.getByLabelText('Cambiar logotipo')).toBeInTheDocument()
      expect(URL.revokeObjectURL).toHaveBeenCalledWith('blob:vista')
      expect(screen.queryByRole('button', { name: 'Guardar logotipo' })).not.toBeInTheDocument()
    })

    it('cancelar regresa al logotipo actual', async () => {
      obtener.mockResolvedValue(CON_LOGOTIPO)
      await renderizar()
      elegir('Cambiar logotipo', png)

      fireEvent.click(boton('Cancelar'))

      expect(screen.getByRole('img', { name: 'Logotipo de la empresa' })).toBeInTheDocument()
      expect(subir).not.toHaveBeenCalled()
    })

    it('cerrar el selector sin elegir no cambia nada', async () => {
      await renderizar()

      elegir('Elegir logotipo')

      expect(screen.queryByRole('img')).not.toBeInTheDocument()
      expect(screen.getByLabelText('Elegir logotipo')).not.toHaveAttribute('aria-invalid')
    })

    it('un archivo de otro tipo no se envía y se explica; uno bueno quita el error', async () => {
      await renderizar()

      elegir('Elegir logotipo', new File(['x'], 'logo.svg', { type: 'image/svg+xml' }))

      expect(screen.getByLabelText('Elegir logotipo')).toHaveAccessibleDescription(
        'El logotipo debe ser una imagen PNG o JPEG. PNG o JPEG de hasta 1 MB. Aparecerá en cotizaciones y facturas.',
      )
      expect(screen.queryByRole('img')).not.toBeInTheDocument()
      elegir('Elegir logotipo', png)
      expect(screen.getByLabelText('Elegir logotipo')).not.toHaveAttribute('aria-invalid')
    })

    it('si el servidor lo rechaza muestra su motivo y deja reintentar', async () => {
      subir.mockRejectedValueOnce(
        new ApiError(400, 'Revisa los datos.', { errors: { archivo: ['El logotipo debe ser una imagen PNG o JPEG.'] } }),
      )
      subir.mockRejectedValueOnce(new ApiError(413, 'Lo que enviaste pesa más de lo que esta dirección acepta.'))
      await renderizar()
      elegir('Elegir logotipo', png)

      fireEvent.click(boton('Guardar logotipo'))
      expect(await screen.findByText('El logotipo debe ser una imagen PNG o JPEG.')).toBeInTheDocument()
      fireEvent.click(boton('Guardar logotipo'))

      expect(await screen.findByText('Lo que enviaste pesa más de lo que esta dirección acepta.')).toBeInTheDocument()
      fireEvent.click(boton('Cancelar'))
      await waitFor(() => expect(screen.getByLabelText('Elegir logotipo')).not.toHaveAttribute('aria-invalid'))
    })
  })
})
