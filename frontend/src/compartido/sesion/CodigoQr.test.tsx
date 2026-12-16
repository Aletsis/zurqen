import { render, screen } from '@testing-library/react'
import { encode } from 'uqr'
import { describe, expect, it } from 'vitest'
import CodigoQr from './CodigoQr.tsx'

describe('CodigoQr', () => {
  it('dibuja cada módulo oscuro del QR como un cuadro de 1×1', () => {
    const texto = 'otpauth://totp/ZURQEN:ana%40empresa.mx?secret=ABCDEFGH'
    const { size, data } = encode(texto, { ecc: 'M', border: 2 })

    render(<CodigoQr texto={texto} etiqueta="QR de prueba" />)

    const svg = screen.getByRole('img', { name: 'QR de prueba' })
    expect(svg).toHaveAttribute('viewBox', `0 0 ${size} ${size}`)
    const trazo = svg.querySelector('path')!.getAttribute('d')!
    const cuadros = trazo.match(/M\d+ \d+h1v1h-1z/g)!
    expect(cuadros.join('')).toBe(trazo)
    expect(cuadros).toHaveLength(data.flat().filter(Boolean).length)
    const oscuro = data.findIndex((fila) => fila.some(Boolean))
    expect(cuadros[0]).toBe(`M${data[oscuro].indexOf(true)} ${oscuro}h1v1h-1z`)
    expect(svg.querySelector('rect')).toHaveAttribute('width', String(size))
  })

  it('deja un margen claro alrededor del código', () => {
    const { data } = encode('hola', { ecc: 'M', border: 2 })
    const { container } = render(<CodigoQr texto="hola" etiqueta="QR" />)

    expect(data[0].some(Boolean)).toBe(false)
    expect(container.querySelector('path')!.getAttribute('d')).not.toMatch(/M\d+ 0h/)
  })
})
