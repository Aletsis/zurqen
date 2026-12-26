import { type MockInstance, beforeEach, describe, expect, it, vi } from 'vitest'
import { modulosDePrueba } from '../../pruebas/modulos.ts'
import { FUNCIONES, matrizDePrueba } from '../../pruebas/permisos.ts'
import { JUAREZ, JUAREZ_CAPTURADA } from '../../pruebas/direcciones.ts'
import {
  type PermisosDeFuncion,
  type Serie,
  type Sucursal,
  type UsuarioDeEmpresa,
  activarSerie,
  activarSucursal,
  cambiarDatosFiscales,
  cambiarNumeroDeEmpleadoObligatorio,
  cambiarModulo,
  cambiarPermisos,
  cambiarPrefijoDeSerie,
  crearFuncion,
  crearSerie,
  crearSucursal,
  crearUsuario,
  desactivarSerie,
  desactivarSucursal,
  desactivarUsuario,
  editarSucursal,
  editarUsuario,
  elegirSeriePredeterminada,
  eliminarFuncion,
  listarBitacora,
  listarFuncionesAsignables,
  listarModulos,
  listarSeries,
  listarSucursales,
  listarTodasLasSucursales,
  listarUsuarios,
  obtenerEmpresa,
  obtenerFiltrosDeBitacora,
  obtenerPermisos,
  renombrarFuncion,
  restablecerContrasena,
  restablecerSegundoFactor,
  urlDelLogotipo,
} from './api.ts'

let fetch: MockInstance<typeof globalThis.fetch>
const peticion = () => fetch.mock.calls[0][0] as Request

describe('API de permisos (RF-NUC-03)', () => {
  beforeEach(() => {
    fetch = vi.spyOn(globalThis, 'fetch')
  })

  it('obtiene la matriz de la empresa', async () => {
    fetch.mockResolvedValue(Response.json(matrizDePrueba()))

    await expect(obtenerPermisos()).resolves.toEqual(matrizDePrueba())
    expect(peticion().method).toBe('GET')
    expect(new URL(peticion().url).pathname).toBe('/api/v1/nucleo/permisos')
  })

  it('cambia las funciones indicadas con el encabezado anti-CSRF y regresa la matriz nueva', async () => {
    const nueva = matrizDePrueba({ Ventas: ['VerFacturas'] })
    fetch.mockResolvedValue(Response.json(nueva))
    const funciones: PermisosDeFuncion[] = [
      { funcionId: FUNCIONES.Ventas.id, permisos: ['VerFacturas'], segundoFactorObligatorio: true },
    ]

    await expect(cambiarPermisos(funciones)).resolves.toEqual(nueva)
    expect(peticion().method).toBe('PUT')
    expect(new URL(peticion().url).pathname).toBe('/api/v1/nucleo/permisos')
    expect(peticion().headers.get('X-Zurqen')).toBe('1')
    expect(await peticion().json()).toEqual({ funciones })
  })

  it('agrega, renombra y elimina una función', async () => {
    fetch.mockImplementation(async () => Response.json(matrizDePrueba()))
    const nueva = { nombre: 'Almacén', plantilla: null }

    await expect(crearFuncion(nueva)).resolves.toEqual(matrizDePrueba())
    expect([peticion().method, new URL(peticion().url).pathname]).toEqual(['POST', '/api/v1/nucleo/permisos/funciones'])
    expect(await peticion().json()).toEqual(nueva)
    fetch.mockClear()

    await expect(renombrarFuncion('f1', 'Bodega')).resolves.toEqual(matrizDePrueba())
    expect([peticion().method, new URL(peticion().url).pathname]).toEqual([
      'PUT',
      '/api/v1/nucleo/permisos/funciones/f1',
    ])
    expect(await peticion().json()).toEqual({ nombre: 'Bodega' })
    fetch.mockClear()

    await expect(eliminarFuncion('f1')).resolves.toEqual(matrizDePrueba())
    expect([peticion().method, new URL(peticion().url).pathname]).toEqual([
      'DELETE',
      '/api/v1/nucleo/permisos/funciones/f1',
    ])
  })

  it('un candado (422) se lanza con el mensaje del servidor', async () => {
    fetch.mockResolvedValue(
      Response.json({ detail: 'El segundo factor siempre es obligatorio para Dirección.' }, { status: 422 }),
    )

    await expect(cambiarPermisos([])).rejects.toThrow('El segundo factor siempre es obligatorio para Dirección.')
  })
})

const usuario: UsuarioDeEmpresa = {
  id: 'u2',
  nombre: 'Beto',
  apellidoPaterno: 'Ruiz',
  apellidoMaterno: null,
  nombreCompleto: 'Beto Ruiz',
  numeroDeEmpleado: 'E-2',
  correo: 'beto@empresa.mx',
  activo: true,
  funciones: [{ id: FUNCIONES.Ventas.id, nombre: 'Ventas' }],
  segundoFactorActivo: false,
  debeCambiarContrasena: true,
}

describe('API de usuarios (RF-NUC-03)', () => {
  beforeEach(() => {
    fetch = vi.spyOn(globalThis, 'fetch')
  })

  it('lista las personas y pide la página siguiente con el cursor', async () => {
    const pagina = { elementos: [usuario], siguienteCursor: null }
    fetch.mockResolvedValue(Response.json(pagina))

    await expect(listarUsuarios('abc')).resolves.toEqual(pagina)
    const url = new URL(peticion().url)
    expect(peticion().method).toBe('GET')
    expect(url.pathname).toBe('/api/v1/nucleo/usuarios')
    expect(url.searchParams.get('cursor')).toBe('abc')
  })

  it('la primera página va sin cursor', async () => {
    fetch.mockResolvedValue(Response.json({ elementos: [], siguienteCursor: null }))

    await listarUsuarios()

    expect(new URL(peticion().url).searchParams.has('cursor')).toBe(false)
  })

  it('lista las funciones asignables', async () => {
    const funciones = [{ id: FUNCIONES.Direccion.id, nombre: 'Dirección', esDireccion: true }]
    fetch.mockResolvedValue(Response.json(funciones))

    await expect(listarFuncionesAsignables()).resolves.toEqual(funciones)
    expect(new URL(peticion().url).pathname).toBe('/api/v1/nucleo/usuarios/funciones')
  })

  it('da de alta y regresa la contraseña temporal', async () => {
    const creado = { usuario, contrasenaTemporal: 'temp-oral' }
    fetch.mockResolvedValue(Response.json(creado, { status: 201 }))
    const nuevo = {
      nombre: 'Beto',
      apellidoPaterno: 'Ruiz',
      apellidoMaterno: '',
      numeroDeEmpleado: 'E-2',
      correo: 'beto@empresa.mx',
      funciones: [FUNCIONES.Ventas.id],
    }

    await expect(crearUsuario(nuevo)).resolves.toEqual(creado)
    expect(peticion().method).toBe('POST')
    expect(new URL(peticion().url).pathname).toBe('/api/v1/nucleo/usuarios')
    expect(peticion().headers.get('X-Zurqen')).toBe('1')
    expect(await peticion().json()).toEqual(nuevo)
  })

  it('edita los datos y las funciones de una persona (RF-NUC-11)', async () => {
    fetch.mockResolvedValue(Response.json(usuario))
    const datos = {
      nombre: 'Beto',
      apellidoPaterno: 'Ruiz',
      apellidoMaterno: '',
      numeroDeEmpleado: 'E-2',
      funciones: [FUNCIONES.Ventas.id],
    }

    await expect(editarUsuario('u2', datos)).resolves.toEqual(usuario)
    expect(peticion().method).toBe('PUT')
    expect(new URL(peticion().url).pathname).toBe('/api/v1/nucleo/usuarios/u2')
    expect(peticion().headers.get('X-Zurqen')).toBe('1')
    expect(await peticion().json()).toEqual(datos)
  })

  it('cambia si el número de empleado es obligatorio (RF-NUC-11)', async () => {
    fetch.mockResolvedValue(Response.json({ numeroDeEmpleadoObligatorio: true }))

    await expect(cambiarNumeroDeEmpleadoObligatorio(true)).resolves.toEqual({ numeroDeEmpleadoObligatorio: true })
    expect(peticion().method).toBe('PUT')
    expect(new URL(peticion().url).pathname).toBe('/api/v1/nucleo/empresa/numero-de-empleado-obligatorio')
    expect(peticion().headers.get('X-Zurqen')).toBe('1')
    expect(await peticion().json()).toEqual({ obligatorio: true })
  })

  it('desactiva a una persona', async () => {
    fetch.mockResolvedValue(Response.json({ ...usuario, activo: false }))

    await expect(desactivarUsuario('u2')).resolves.toEqual({ ...usuario, activo: false })
    expect(peticion().method).toBe('POST')
    expect(new URL(peticion().url).pathname).toBe('/api/v1/nucleo/usuarios/u2/desactivar')
  })

  it('restablece la contraseña y regresa solo la temporal', async () => {
    fetch.mockResolvedValue(Response.json({ contrasenaTemporal: 'otra-temporal' }))

    await expect(restablecerContrasena('u2')).resolves.toBe('otra-temporal')
    expect(peticion().method).toBe('POST')
    expect(new URL(peticion().url).pathname).toBe('/api/v1/nucleo/usuarios/u2/restablecer-contrasena')
  })

  it('restablece el segundo factor y regresa a la persona (RF-NUC-02)', async () => {
    fetch.mockResolvedValue(Response.json({ ...usuario, segundoFactorActivo: false }))

    await expect(restablecerSegundoFactor('u2')).resolves.toEqual({ ...usuario, segundoFactorActivo: false })
    expect(peticion().method).toBe('POST')
    expect(new URL(peticion().url).pathname).toBe('/api/v1/nucleo/usuarios/u2/restablecer-segundo-factor')
  })

  it('una regla de Dirección (422) se lanza con el mensaje del servidor', async () => {
    fetch.mockResolvedValue(Response.json({ detail: 'No puedes quitarte la función de Dirección.' }, { status: 422 }))

    const datos = { nombre: 'Ana', apellidoPaterno: 'López', apellidoMaterno: null, numeroDeEmpleado: null, funciones: [] }

    await expect(editarUsuario('u1', datos)).rejects.toThrow('No puedes quitarte la función de Dirección.')
  })
})

describe('API de la bitácora (RF-NUC-05)', () => {
  beforeEach(() => {
    fetch = vi.spyOn(globalThis, 'fetch')
  })

  it('lista con los filtros y el cursor indicados', async () => {
    const pagina = { elementos: [], siguienteCursor: 'c2' }
    fetch.mockResolvedValue(Response.json(pagina))

    await expect(
      listarBitacora(
        { usuario: 'u2', accion: 'sesion.iniciada', desde: '2026-12-01T06:00:00.000Z', hasta: '2026-12-02T06:00:00.000Z' },
        'c1',
      ),
    ).resolves.toEqual(pagina)
    const url = new URL(peticion().url)
    expect(peticion().method).toBe('GET')
    expect(url.pathname).toBe('/api/v1/nucleo/bitacora')
    expect(Object.fromEntries(url.searchParams)).toEqual({
      usuario: 'u2',
      accion: 'sesion.iniciada',
      desde: '2026-12-01T06:00:00.000Z',
      hasta: '2026-12-02T06:00:00.000Z',
      cursor: 'c1',
    })
  })

  it('sin filtros no manda parámetros', async () => {
    fetch.mockResolvedValue(Response.json({ elementos: [], siguienteCursor: null }))

    await listarBitacora({})

    expect(new URL(peticion().url).search).toBe('')
  })

  it('obtiene las opciones de los filtros', async () => {
    const filtros = { personas: [{ id: 'u1', nombre: 'Ana', correo: 'ana@empresa.mx' }], acciones: ['sesion.iniciada'] }
    fetch.mockResolvedValue(Response.json(filtros))

    await expect(obtenerFiltrosDeBitacora()).resolves.toEqual(filtros)
    expect(new URL(peticion().url).pathname).toBe('/api/v1/nucleo/bitacora/filtros')
  })
})

describe('API de módulos (RF-NUC-13)', () => {
  beforeEach(() => {
    fetch = vi.spyOn(globalThis, 'fetch')
  })

  it('lista los módulos con su estado', async () => {
    fetch.mockResolvedValue(Response.json(modulosDePrueba()))

    await expect(listarModulos()).resolves.toEqual(modulosDePrueba())
    expect(peticion().method).toBe('GET')
    expect(new URL(peticion().url).pathname).toBe('/api/v1/nucleo/modulos')
  })

  it('activa o desactiva uno por su clave con el encabezado anti-CSRF y regresa todos', async () => {
    fetch.mockResolvedValue(Response.json(modulosDePrueba(['comercial'])))

    await expect(cambiarModulo('comercial', true)).resolves.toEqual(modulosDePrueba(['comercial']))
    expect(peticion().method).toBe('PUT')
    expect(new URL(peticion().url).pathname).toBe('/api/v1/nucleo/modulos/comercial')
    expect(peticion().headers.get('X-Zurqen')).toBe('1')
    expect(await peticion().json()).toEqual({ activo: true })
  })

  it('un 422 llega con el mensaje del servidor', async () => {
    fetch.mockResolvedValue(
      Response.json({ title: 'Regla', detail: 'Para activar Facturación primero activa: Comercial.' }, { status: 422 }),
    )

    await expect(cambiarModulo('facturacion', true)).rejects.toThrow('Para activar Facturación primero activa: Comercial.')
  })
})

describe('API de la empresa (RF-NUC-06, RF-NUC-10)', () => {
  const empresa = { rfc: 'ABC010101AB1', razonSocial: 'ABC', regimenFiscal: '601', codigoPostal: '64000', domicilio: JUAREZ, logotipo: null }

  beforeEach(() => {
    fetch = vi.spyOn(globalThis, 'fetch').mockImplementation(async () => Response.json(empresa))
  })

  it('obtiene los datos de la empresa activa', async () => {
    await expect(obtenerEmpresa()).resolves.toEqual(empresa)
    expect(peticion().method).toBe('GET')
    expect(new URL(peticion().url).pathname).toBe('/api/v1/nucleo/empresa')
  })

  it('cambia los datos fiscales', async () => {
    const datos = {
      rfc: 'ABC010101AB1',
      razonSocial: 'ABC',
      regimenFiscal: '601',
      domicilio: JUAREZ_CAPTURADA,
      sinRetencionDeIsr: false,
      estimuloFronterizo: 'Ninguno' as const,
    }

    await expect(cambiarDatosFiscales(datos)).resolves.toEqual(empresa)
    expect(peticion().method).toBe('PUT')
    expect(new URL(peticion().url).pathname).toBe('/api/v1/nucleo/empresa')
    expect(peticion().headers.get('X-Zurqen')).toBe('1')
    expect(await peticion().json()).toEqual(datos)
  })

  it('la dirección del logotipo cambia con su versión', () => {
    expect(new URL(urlDelLogotipo('v 1')).pathname).toBe('/api/v1/nucleo/empresa/logotipo')
    expect(new URL(urlDelLogotipo('v 1')).search).toBe('?v=v%201')
  })
})

describe('API de sucursales (RF-NUC-14)', () => {
  const sucursal: Sucursal = { id: 's1', clave: 'NORTE', nombre: 'Norte', codigoPostal: '64000', direccion: JUAREZ, activa: true }
  const datos = { clave: 'NORTE', nombre: 'Norte', direccion: JUAREZ_CAPTURADA }
  const RUTA = '/api/v1/nucleo/sucursales'

  beforeEach(() => {
    fetch = vi.spyOn(globalThis, 'fetch').mockImplementation(async () => Response.json(sucursal))
  })

  it('lista por páginas', async () => {
    const pagina = { elementos: [sucursal], siguienteCursor: 'c2' }
    fetch.mockResolvedValue(Response.json(pagina))

    await expect(listarSucursales('c1')).resolves.toEqual(pagina)
    expect(peticion().method).toBe('GET')
    expect(new URL(peticion().url).pathname).toBe(RUTA)
    expect(new URL(peticion().url).search).toBe('?cursor=c1')
  })

  it.each([
    ['agrega', () => crearSucursal(datos), 'POST', RUTA],
    ['edita', () => editarSucursal('s1', datos), 'PUT', `${RUTA}/s1`],
  ])('%s con los datos capturados', async (_, llamar, metodo, ruta) => {
    await expect(llamar()).resolves.toEqual(sucursal)
    expect(peticion().method).toBe(metodo)
    expect(new URL(peticion().url).pathname).toBe(ruta)
    expect(peticion().headers.get('X-Zurqen')).toBe('1')
    expect(await peticion().json()).toEqual(datos)
  })

  it.each([
    ['desactivar', desactivarSucursal],
    ['activar', activarSucursal],
  ])('%s usa su propia ruta', async (accion, llamar) => {
    await expect(llamar('s1')).resolves.toEqual(sucursal)
    expect(peticion().method).toBe('POST')
    expect(new URL(peticion().url).pathname).toBe(`${RUTA}/s1/${accion}`)
  })
})

describe('API de series (RF-NUC-09)', () => {
  const serie: Serie = {
    id: 'f1',
    sucursalId: 's1',
    tipoDocumento: 'Factura',
    prefijo: 'A',
    siguienteFolio: 1,
    activa: true,
    predeterminada: true,
  }
  const RUTA = '/api/v1/nucleo/series'

  beforeEach(() => {
    fetch = vi.spyOn(globalThis, 'fetch').mockImplementation(async () => Response.json(serie))
  })

  it('lista por páginas y por sucursal', async () => {
    const pagina = { elementos: [serie], siguienteCursor: null }
    fetch.mockImplementation(async () => Response.json(pagina))

    await expect(listarSeries('s1', 'c1')).resolves.toEqual(pagina)
    await listarSeries()

    const urls = fetch.mock.calls.map(([p]) => new URL((p as Request).url))
    expect(urls.map((u) => u.pathname + u.search)).toEqual([`${RUTA}?sucursalId=s1&cursor=c1`, RUTA])
  })

  it('agrega con los datos capturados', async () => {
    const datos = { sucursalId: 's1', tipoDocumento: 'Factura', prefijo: 'a' } as const

    await expect(crearSerie(datos)).resolves.toEqual(serie)
    expect(peticion().method).toBe('POST')
    expect(new URL(peticion().url).pathname).toBe(RUTA)
    expect(await peticion().json()).toEqual(datos)
  })

  it('cambia solo el prefijo', async () => {
    await expect(cambiarPrefijoDeSerie('f1', 'b')).resolves.toEqual(serie)
    expect(peticion().method).toBe('PUT')
    expect(new URL(peticion().url).pathname).toBe(`${RUTA}/f1`)
    expect(await peticion().json()).toEqual({ prefijo: 'b' })
  })

  it.each([
    ['predeterminada', elegirSeriePredeterminada],
    ['desactivar', desactivarSerie],
    ['activar', activarSerie],
  ])('%s usa su propia ruta', async (accion, llamar) => {
    await expect(llamar('f1')).resolves.toEqual(serie)
    expect(peticion().method).toBe('POST')
    expect(new URL(peticion().url).pathname).toBe(`${RUTA}/f1/${accion}`)
  })

  it('junta todas las páginas de sucursales para elegir una', async () => {
    const [a, b] = ['s1', 's2'].map((id) => ({ id, clave: id, nombre: id, codigoPostal: '64000', direccion: null, activa: true }))
    fetch
      .mockResolvedValueOnce(Response.json({ elementos: [a], siguienteCursor: 'c2' }))
      .mockResolvedValueOnce(Response.json({ elementos: [b], siguienteCursor: null }))

    await expect(listarTodasLasSucursales()).resolves.toEqual([a, b])
    expect(fetch.mock.calls.map(([p]) => new URL((p as Request).url).search)).toEqual(['', '?cursor=c2'])
  })
})
