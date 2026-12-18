import { useEffect, useState } from 'react'

/** El valor cuando deja de cambiar por un momento: así no se consulta al servidor por cada tecla. */
export function useRetrasado<T>(valor: T, milisegundos = 300): T {
  const [retrasado, setRetrasado] = useState(valor)
  useEffect(() => {
    const espera = setTimeout(() => setRetrasado(valor), milisegundos)
    return () => clearTimeout(espera)
  }, [valor, milisegundos])
  return retrasado
}
