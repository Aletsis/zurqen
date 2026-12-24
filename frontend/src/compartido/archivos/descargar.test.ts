import { afterEach, expect, it, vi } from 'vitest'
import { descargar } from './descargar.ts'

afterEach(() => void vi.useRealTimers())

it('entrega el archivo con su nombre y lo libera después', () => {
  vi.useFakeTimers()
  URL.createObjectURL = vi.fn(() => 'blob:archivo')
  URL.revokeObjectURL = vi.fn()
  const clics: [string, string][] = []
  vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
    clics.push([this.href, this.download])
  })
  const archivo = new Blob(['x'])

  descargar(archivo, 'F12.pdf')

  expect(URL.createObjectURL).toHaveBeenCalledWith(archivo)
  expect(clics).toEqual([['blob:archivo', 'F12.pdf']])
  vi.advanceTimersByTime(59_999)
  expect(URL.revokeObjectURL).not.toHaveBeenCalled()
  vi.advanceTimersByTime(1)
  expect(URL.revokeObjectURL).toHaveBeenCalledWith('blob:archivo')
})
