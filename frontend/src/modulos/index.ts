import type { DefinicionDeModulo } from '../compartido/modulos/definicion.ts'
import { comercial } from './comercial/modulo.ts'
import { configuracion } from './configuracion/modulo.ts'
import { contabilidad } from './contabilidad/modulo.ts'
import { facturacion } from './facturacion/modulo.ts'
import { impuestos } from './impuestos/modulo.ts'

/** Módulos en el orden del menú. Para agregar uno, crea su carpeta y regístralo aquí. */
export const modulos: readonly DefinicionDeModulo[] = [comercial, facturacion, impuestos, contabilidad, configuracion]
