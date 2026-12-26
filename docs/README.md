# Documentación de ZURQEN

Parte del documento de diseño del 15 de diciembre de 2026 y se actualiza en cada PR que cambia un requisito,
una decisión o una convención. Está en Markdown para leerla y revisarla junto al código.

## Documentos

| Documento | Para qué sirve | Contenido |
| --- | --- | --- |
| [Diseño](diseno.md) | Entender qué es ZURQEN y por qué se construye así | Resumen y alcance, stack, arquitectura, módulos funcionales, modelo de datos, seguridad, roadmap y decisiones abiertas |
| [PRD](prd.md) | Saber qué se construye y para quién | Problema, usuarios, objetivos, alcance por versión e historias de usuario (`HU-*`) |
| [SRS](srs.md) | Saber qué debe cumplir el software y cómo se verifica | Requisitos funcionales (`RF-*`), interfaces externas y no funcionales (`RNF-*`), según ISO/IEC/IEEE 29148 |
| [Arquitectura y sprints](arquitectura-y-sprints.md) | Escribir código que respete las reglas del proyecto | Monolito modular, reglas de dependencia, eventos, estructura de la solución, convenciones, proceso de trabajo y plan de sprints |
| [S1 · Acceso seguro](sprints/s1-acceso-seguro.md) | Plan del sprint 1 (15 al 23 de diciembre de 2026) | Decisiones, plan por día, PRs y demo |
| [S2 · Datos para facturar](sprints/s2-datos-para-facturar.md) | Plan del sprint 2 (28 de diciembre de 2026 al 20 de enero de 2027) | Decisiones, plan por día, PRs y demo |
| [S3 · Primera factura timbrada](sprints/s3-primera-factura.md) | Plan del sprint 3 (22 de diciembre de 2026 al 8 de enero de 2027) | Decisiones, plan por día, PRs y demo |
| [S4 · Crédito y cotización](sprints/s4-credito-y-cotizacion.md) | Propuesta del plan del sprint 4 (8 al 19 de febrero de 2027), sin aprobar | Decisiones y preguntas por responder, plan por día y PRs |

Para instalar, configurar y correr el proyecto: [README](../README.md). Para las reglas que se aplican al escribir
código (multiempresa, sesión, permisos, bitácora, pruebas): [CLAUDE.md](../CLAUDE.md).

## Por dónde empezar

- **Producto o negocio**: PRD → Diseño (alcance y roadmap) → calendario de [Arquitectura y sprints](arquitectura-y-sprints.md#calendario).
- **Desarrollo**: Diseño (arquitectura) → [Arquitectura y sprints](arquitectura-y-sprints.md) (reglas y convenciones) →
  SRS (requisitos del sprint en curso) → plan del sprint en curso.
- **Revisión de un PR**: los IDs que cita el PR en el SRS, y su apartado en el plan del sprint.

## Cómo se rastrea un requisito

```mermaid
flowchart LR
    hu["Historia<br/>HU-* (PRD)"] --> rf["Requisito<br/>RF-* / RNF-* (SRS)"]
    rf --> sprint["Sprint y PR<br/>(plan del sprint)"]
    sprint --> codigo["Commits, pruebas y PR<br/>citan el ID"]
```

*Cada historia del PRD se detalla en requisitos del SRS; cada requisito dice en qué sprint se entrega.*

Los requisitos se citan por su ID en PRs, commits y pruebas (por ejemplo `RF-NUC-04` o `RNF-SEG-02`). Los prefijos son
el módulo: `NUC` Núcleo, `FIS` Fiscal, `COM` Comercial, `FAC` Facturación, `IMP` Impuestos, `CON` Contabilidad y
`REP` Reportes; en los no funcionales, `SEG` seguridad, `DIS` disponibilidad, `CUM` cumplimiento, `EXA` exactitud,
`REN` rendimiento y `MAN` mantenibilidad.

## Cómo se mantienen

- Un cambio de alcance, de requisito o de convención se hace en el mismo PR que el código que lo implementa,
  para que la documentación y el código no se separen.
- Los planes de sprint registran lo que se decidió en su momento: al cambiar un requisito se actualizan el PRD, el SRS
  o el diseño, y el plan del sprint solo anota el ajuste.
- Los diagramas están en [Mermaid](https://mermaid.js.org/), que GitHub dibuja directamente.
- Las fechas se escriben completas ("15 de diciembre de 2026"), no relativas ("la semana pasada").
