import { renderHook, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import ProveedorDeConsultas from '../consultas/ProveedorDeConsultas.tsx'
import { listarClavesSat } from './api.ts'
import { useNombreDeClave } from './claves.ts'

vi.mock('./api.ts', () => ({ listarClavesSat: vi.fn() }))
const listar = vi.mocked(listarClavesSat)

const nombrar = (clave: string) =>
  renderHook(() => useNombreDeClave('FormaPago', clave), { wrapper: ProveedorDeConsultas }).result

const TRANSFERENCIA = {
  clave: '03',
  descripcion: 'Transferencia electrónica de fondos',
  vigenteDesde: '2022-01-01',
  vigenteHasta: null,
  atributos: {},
}

describe('useNombreDeClave', () => {
  beforeEach(() => void listar.mockReset().mockResolvedValue([{ ...TRANSFERENCIA, clave: '01' }, TRANSFERENCIA]))

  it('pone el nombre junto a la clave', async () => {
    const nombre = nombrar('03')

    expect(nombre.current).toBe('03')
    await waitFor(() => expect(nombre.current).toBe('03 · Transferencia electrónica de fondos'))
    expect(listar).toHaveBeenCalledExactlyOnceWith('FormaPago', expect.anything())
  })

  it('si no está en el catálogo o no se pudo leer, deja la clave', async () => {
    const nombre = nombrar('98')
    await waitFor(() => expect(listar).toHaveBeenCalled())
    expect(nombre.current).toBe('98')

    listar.mockRejectedValue(new Error('sin red'))
    expect(nombrar('03').current).toBe('03')
  })
})
