import { useQuery } from '@tanstack/react-query'
import { render, screen } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../api/errores.ts'
import ProveedorDeConsultas from './ProveedorDeConsultas.tsx'

function Dato({ leer }: { leer: () => Promise<string> }) {
  const { data, error } = useQuery({ queryKey: ['dato'], queryFn: leer, retryDelay: 0 })
  return <p>{error?.message ?? data ?? 'cargando'}</p>
}

const renderizar = (leer: () => Promise<string>, key = 'a') => (
  <ProveedorDeConsultas key={key}>
    <Dato leer={leer} />
  </ProveedorDeConsultas>
)

describe('ProveedorDeConsultas', () => {
  it('un 4xx no se reintenta', async () => {
    const leer = vi.fn().mockRejectedValue(new ApiError(499, 'No.'))
    render(renderizar(leer))

    expect(await screen.findByText('No.')).toBeInTheDocument()
    expect(leer).toHaveBeenCalledTimes(1)
  })

  it.each([new ApiError(500, 'Falla.'), new TypeError('Falla.')])('una falla pasajera se reintenta dos veces', async (falla) => {
    const leer = vi.fn().mockRejectedValue(falla)
    render(renderizar(leer))

    expect(await screen.findByText('Falla.')).toBeInTheDocument()
    expect(leer).toHaveBeenCalledTimes(3)
  })

  it('otra sesión empieza sin nada de la anterior', async () => {
    const { rerender } = render(renderizar(async () => 'de Ana', 'ana'))
    await screen.findByText('de Ana')

    rerender(renderizar(() => new Promise(() => {}), 'beto'))

    expect(screen.getByText('cargando')).toBeInTheDocument()
  })
})
