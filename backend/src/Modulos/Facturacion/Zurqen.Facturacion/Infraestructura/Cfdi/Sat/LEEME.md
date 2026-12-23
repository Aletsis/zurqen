# Archivos del SAT para el CFDI 4.0

Copia fija y sin cambios (S3, D12): al facturar no se lee nada del sitio del SAT. Descargados por HTTPS el 23 de diciembre de 2026.

| Archivo | Origen en `https://www.sat.gob.mx/sitio_internet/` | Publicado | SHA-256 |
| --- | --- | --- | --- |
| `cfdv40.xsd` | `cfd/4/cfdv40.xsd` | 4 jun 2024 | `2489b5b535f5cbc6a6c2db6132620de1833f85372512d01deea62880e700e276` |
| `tdCFDI.xsd` | `cfd/tipoDatos/tdCFDI/tdCFDI.xsd` | 4 jun 2024 | `b3b81fe4017b95d5477f23a32f47e8b0571683cfddfff1330508c75e02b504cd` |
| `catCFDI.xsd` | `cfd/catalogos/catCFDI.xsd` | 13 dic 2024 | `6c58936cb77576f839a4d7915953ceaf252b9eb9319f9458fe5bb67ae2bb0bb1` |
| `cadenaoriginal_4_0.xslt` | `cfd/4/cadenaoriginal_4_0/cadenaoriginal_4_0.xslt` | 17 abr 2026 | `b0559b380e73b850ca8a3da53b077a6051a09d87068d8d98e82dfd4acfba7565` |
| `utilerias.xslt` | `cfd/2/cadenaoriginal_2_0/utilerias.xslt` | 8 ago 2020 | `1f7e9c9c04b2239cdf0928e6471d4f48165535c4d4d3ea445ec310b65cdf6c2c` |

Las plantillas de los complementos que incluye `cadenaoriginal_4_0.xslt` no están: ningún CFDI de ZURQEN los lleva todavía.
Agrégalas a `ArchivosDelSat` con el primero (el complemento de pagos, en el S4).

`catCFDI.xsd` lista las claves de los catálogos. Al importar una versión nueva de los catálogos, revisa si el SAT también publicó otra
de este archivo: una clave nueva que no esté aquí impediría timbrar.
