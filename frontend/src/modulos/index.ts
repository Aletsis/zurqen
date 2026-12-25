import type { DefinicionDeModulo } from '../compartido/modulos/definicion.ts'
import { comercial } from './comercial/modulo.ts'
import { configuracion } from './configuracion/modulo.ts'
import { facturacion } from './facturacion/modulo.ts'

/** Módulos en el orden del menú. Para agregar uno, crea su carpeta y regístralo aquí cuando ya tenga algo que usar. */
export const modulos: readonly DefinicionDeModulo[] = [comercial, facturacion, configuracion]
