# Req 11 - Notificación a Tesorería por sede al aprobar una Orden de Pago

## Requerimiento

Cada vez que se aprueba por completo una Orden de Pago se notifica a Tesorería con los correos del parámetro `TESORERIA_EMAILS`. Adicionalmente se debe notificar a los usuarios con el rol `TESORERIA` de la sede de la orden.

## Análisis

Factible. No requiere cambios de base de datos, parámetros nuevos ni cambios en la plantilla del correo.

- Código actual: `OrdenPagoAprobacionService.NotificarTesoreriaAsync`.
- Rol: `SHM_SEG_ROL.CODIGO = 'TESORERIA'`, relacionado por `SHM_SEG_USUARIO.ID_ROL`.
- Sede del usuario: `SHM_SEG_USUARIO_SEDE` (un usuario puede tener varias sedes).
- Sede de la orden: `SHM_ORDEN_PAGO.ID_SEDE`.

## Decisiones confirmadas

| # | Tema | Decisión |
|---|------|----------|
| 1 | Perfil Tesorería | Es el **rol** `TESORERIA` (no un perfil de aprobación). |
| 2 | Usuarios del rol | Solo los **asignados a la sede de la orden** (usuarios activos y con correo). Si no hay ninguno en la sede, se envía **solo a los correos del parámetro**. |
| 3 | Parámetro `TESORERIA_EMAILS` | Se mantiene como buzón general, además de los usuarios del rol. |
| 4 | Usuarios sin correo o inactivos | Se omiten sin error. La notificación nunca debe hacer fallar la aprobación. |

## Cambios previstos

1. `IUsuarioRepository` / `UsuarioRepository`: consulta nueva de usuarios activos con rol `TESORERIA`, con correo, asignados a una sede dada.
2. `OrdenPagoAprobacionService.NotificarTesoreriaAsync`:
   - Une los correos del parámetro con los de los usuarios del rol en la sede.
   - Quita duplicados (sin distinguir mayúsculas).
   - Ya no sale cuando el parámetro está vacío: solo registra aviso si no hay ningún destinatario.

## Pruebas sugeridas

- Sede con usuarios Tesorería + parámetro con correos: reciben ambos, sin duplicados.
- Sede sin usuarios Tesorería: solo reciben los del parámetro.
- Parámetro vacío y usuarios en la sede: reciben los usuarios.
- Usuario Tesorería de otra sede: no recibe el correo.
- Usuario Tesorería sin correo o inactivo: se omite.

## Pendiente

Ninguna decisión pendiente. Falta la orden "implementalo".
