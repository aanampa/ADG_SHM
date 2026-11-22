# Req 06 - Sincronizar pagos y avisar a la compañía médica: Propuesta de solución

**Fecha:** 2026-11-20
**Estado:** Propuesta para validar

## 1. Requerimiento

- Un proceso que revise las órdenes de pago aprobadas y **sincronice el estado del pago** con SAP.
- Que **avise a la compañía médica** por correo cuando su factura ya fue pagada.
- Evaluar si debe ser un Windows Service.

## 2. Cómo funciona hoy

| Paso | Qué pasa | Dónde |
|------|----------|-------|
| Consultar SAP | El botón **Sincronizar con SAP** de Tesorería consulta `DatosFacturaSet` por cada comprobante de la orden y guarda los datos del pago (`PAGO_ESTADO`, fecha, número de operación, banco, cuenta, monto). **No cambia el estado** de la factura | `TesoreriaController.SincronizarPagoFacturas` |
| Registrar el pago | Tesorería marca manualmente las facturas como pagadas (`FACTURA_ORDEN_PAGO` → `FACTURA_PAGADA`). Cuando todas las facturas de la orden están pagadas, la orden pasa a `PAGADO` | `TesoreriaController.RegistrarPago` |
| Avisar a la compañía | **No existe.** La compañía solo ve el pago si entra al portal | — |
| Proceso automático | **No existe.** Todo se hace a mano, orden por orden | — |

Ya está resuelto lo más costoso: la consulta a SAP, el guardado de los datos del pago y el envío de correos a los usuarios y contactos de la compañía. Falta automatizarlo y agregar el aviso.

## 3. Propuesta

Un proceso que se ejecuta cada cierto tiempo y hace lo siguiente:

1. **Selecciona** las facturas pendientes de pago: estado `FACTURA_ORDEN_PAGO`, de órdenes de pago `APROBADO`, activas.
2. **Consulta a SAP** el estado de cada una, una por una (el mismo servicio de hoy).
3. **Guarda** los datos del pago (`PAGO_*`).
4. **No cambia el estado** de la factura ni de la orden (decisión A): Tesorería sigue registrando el pago a mano, por orden de pago, con **Registrar pago**. El proceso solo sincroniza los datos del pago.
5. **Avisa a la compañía:** un solo correo por compañía en cada ejecución, con la lista de facturas pagadas (comprobante, fecha de pago, monto, banco y número de operación). Va a los usuarios de la compañía, con copia a sus contactos activos, como los demás avisos.
6. **Registra** cada cambio en la bitácora y cada correo en `SHM_EMAIL_LOG` (tipo nuevo `PAGO_FACTURA`).

**Para no avisar dos veces:** una columna nueva en `SHM_PRODUCCION` guarda la fecha en que se notificó el pago (`PAGO_FECHA_NOTIFICACION`). Solo se avisa lo que tiene pago y no tiene esa fecha. Si el correo falla, queda pendiente y se reintenta en la siguiente ejecución.

**Un solo código para todo:** la lógica queda en un servicio de la capa de aplicación. Lo usan el proceso automático, el botón de Tesorería y, si se quiere, un botón "Ejecutar ahora".

## 4. ¿Windows Service?

| Opción | Cómo es | Ventajas | Desventajas |
|--------|---------|----------|-------------|
| **A. Worker Service instalado como Windows Service** (proyecto nuevo `SHM.AppServicioPagos`) | Programa independiente que corre en el servidor y se ejecuta solo, cada X minutos | No depende de IIS; arranca con el servidor; se puede detener y reiniciar sin afectar los portales; el mismo programa se puede correr como consola para pruebas | Un artefacto más que instalar y actualizar; necesita su propia configuración (base de datos, SAP, correo) |
| **B. Tarea dentro del Portal Administrativo** | Un proceso en segundo plano dentro del sitio web | No hay nada nuevo que instalar | Depende de IIS: si el sitio se recicla o queda inactivo, el proceso se detiene; si hay más de un servidor, se ejecutaría repetido |
| **C. Programador de tareas de Windows** | Una tarea programada que ejecuta un programa de consola | Muy simple y fácil de ver y cambiar el horario | También es un programa aparte con su propia configuración; sin reintentos propios |

**Recomendación: opción A.** Es la forma estándar de tener un proceso periódico fiable en un servidor Windows. Como la lógica queda en la capa de aplicación, si más adelante se prefiere C solo cambia el "contenedor", no el código.

## 5. Parámetros (en `SHM_PARAMETRO`, sin recompilar)

| Parámetro | Propuesta |
|-----------|-----------|
| Frecuencia | Cada 30 minutos (a definir) |
| Horario | Solo en horario laboral, por ejemplo 7:00 a 20:00 (a definir) |
| Enviar aviso a las compañías | Sí / No (para poder activarlo el día de la salida) |
| Pausa entre consultas a SAP | Fracción de segundo, para no saturar el servicio |

## 6. Decisiones por confirmar

| # | Pregunta | Por qué importa |
|---|----------|-----------------|
| A | **Decidido:** el proceso periódico **sincroniza los datos del pago y avisa a la compañía**. **No marca** la factura como pagada: Tesorería sigue haciéndolo a mano, por orden de pago, con **Registrar pago**, como hoy. El proceso se requiere porque Tesorería puede olvidar sincronizar | El aviso sale cuando SAP dice `PAGADA`, sin depender de que Tesorería haya registrado el pago en SHM |
| B | **Decidido:** SAP devuelve `PAGADA` en `EstadoPago` cuando la factura está pagada. El proceso solo considera pagada la que trae exactamente ese valor (se compara sin distinguir mayúsculas). En las pruebas solo vimos `PENDIENTE`. Falta saber si un pago puede pasar a otro estado después (por ejemplo, anulado) | Es la regla que decide cuándo es "pagada" |
| C | **Decidido:** no hay pago parcial. Una factura está pagada o no lo está | El aviso y el marcado solo consideran el estado "pagado" de SAP, sin comparar montos |
| D | **Decidido:** se avisa a los usuarios y a los contactos de la compañía (usuarios como destinatarios y contactos activos en copia, como las solicitudes de factura) | Consistencia con los demás correos |
| E | **En validación:** contenido propuesto en la sección 6.1 (importe, serie, número, IGV, detracción, razón social, datos del pago). Falta confirmar si lleva algún adjunto | Define la plantilla |
| F | **Decidido:** correrá en el servidor de aplicaciones. Falta definir la cuenta de Windows con la que se ejecuta el servicio | Necesita acceso a la base de datos, a SAP y al correo; en el servidor de aplicaciones ya se tienen los mismos accesos que los portales |
| G | **Decidido:** sí, se avisa cuando el proceso falla. Los destinatarios se definen en un **parámetro** de `SHM_PARAMETRO` (propuesta: `SINCRONIZACION_PAGOS_EMAILS`, correos separados por `;`, igual que `TESORERIA_EMAILS`). Se envía un solo aviso cuando hay fallas repetidas (por ejemplo, SAP no responde en varias ejecuciones seguidas), no uno por cada intento | Para no enterarse tarde y no saturar los buzones |

## 6.1 Contenido del correo (propuesta)

Vista previa con datos de ejemplo: [prototipo/correo_pago_factura.html](prototipo/correo_pago_factura.html). Usa el mismo estilo de los correos actuales (cabecera morada de Grupo San Pablo, mismo pie).

**Asunto**
- Una factura: `Pago de factura E001-0008014`
- Varias: `Pago de 2 facturas - CLINICA SANTA ANA S.A.C.`

**Destinatarios:** usuarios de la compañía (Para) y contactos activos (CC).

**Cuerpo**
1. Saludo con la **razón social** y el **RUC**.
2. Un bloque por cada comprobante pagado, con una etiqueta verde "PAGADA":

| Dato | Origen | Notas |
|------|--------|-------|
| Tipo, serie y número | `TIPO_COMPROBANTE`, `SERIE`, `NUMERO` | "Factura" o "Recibo por honorarios" |
| Fecha de emisión | `FECHA_EMISION` | |
| Producción y sede | Código de producción y sede | |
| Subtotal | `MTO_SUBTOTAL` | |
| IGV | `MTO_IGV` | Solo en facturas |
| Retención de renta | `MTO_RENTA` | Solo en recibos por honorarios |
| **Importe total** | `MTO_TOTAL` | |
| Detracción (monto y %) | `MTO_DETRACCION`, `PORC_DETRACCION` | Solo si el comprobante tiene detracción |
| Fecha de pago | `PAGO_FECHA` (SAP) | |
| Banco y cuenta de depósito | `PAGO_BANCO`, `PAGO_CUENTA_DEPOSITO` (SAP) | |
| N° de operación | `PAGO_NUMERO_OPERACION` (SAP) | |
| **Monto pagado** | `PAGO_MONTO_PAGADO` (SAP) | Resaltado |

3. **Total pagado** (solo si hay más de un comprobante), un total por cada moneda.
4. Botón **Ver en el Portal** y una nota para consultas con Honorarios Médicos.

**Criterios**
- **Moneda:** el símbolo (`S/` o `US$`) sale de la moneda de la cuenta bancaria de la producción, no se fija en la plantilla.
- **Un correo por compañía** en cada ejecución del proceso, con todas sus facturas recién pagadas.
- **Datos de SAP vacíos** (por ejemplo, sin banco): la fila no se muestra, no se deja en blanco.
- **No se incluyen** montos internos que la compañía no necesita ver.

**Por confirmar:** si el "Monto pagado" que devuelve SAP es el importe neto (total menos detracción o retención), para no mostrar un monto que no cuadre con las otras líneas.

## 7. Cambios técnicos

- Parche SQL: columna `PAGO_FECHA_NOTIFICACION` en `SHM_PRODUCCION` y los parámetros nuevos.
- Servicio de aplicación `SincronizacionPagosService` (selección, consulta, actualización, aviso).
- Correo nuevo en `EmailService` (`EnviarEmailPagoFacturaAsync`, con la misma estructura que los de solicitud y devolución).
- Proyecto `SHM.AppServicioPagos` (Worker Service con `UseWindowsService`).
- El botón **Sincronizar con SAP** de Tesorería pasa a usar el mismo servicio.
- No se tocan las pantallas actuales.

## 8. Riesgos a tener en cuenta

- **Carga sobre SAP:** una consulta por factura pendiente en cada ejecución. Con muchas órdenes abiertas conviene espaciar las consultas y no repetir las facturas que ya están pagadas.
- **Pago anulado en SAP:** si SAP anula un pago ya notificado, el aviso ya salió. Depende de la respuesta B.
- **Dos ejecuciones a la vez:** se evita con un bloqueo (una ejecución a la vez), también cuando Tesorería pulsa el botón.
- **Primer encendido:** al activarlo por primera vez puede haber muchas facturas ya pagadas históricamente. Conviene arrancar con el aviso apagado, revisar, y encenderlo después, o limitar el aviso a pagos desde una fecha.

## 9. Aviso de pago individual (botón en Honorarios)

En el detalle de la producción (Portal Administrativo) aparece el botón **Enviar aviso de pago** cuando SAP informa la factura como `PAGADA`.

- Pide confirmación mostrando a quiénes se envía (usuarios en Para, contactos en CC).
- Si ya se avisó antes, indica la fecha y pide confirmar el **reenvío**.
- Funciona aunque el aviso automático esté apagado (`SINCRONIZACION_PAGOS_AVISO_ACTIVO = N`).
- Usa el mismo correo y los mismos destinatarios que el servicio.
- Llena `PAGO_FECHA_NOTIFICACION` (decisión: opción A), de modo que el servicio automático no vuelva a avisar esa factura. El botón de Tesorería **Sincronizar con SAP** sigue sin enviar correos.
- Deja en la bitácora la acción `AVISO_PAGO` con el usuario que lo envió.
- Requiere el parche P6 (columna `PAGO_FECHA_NOTIFICACION`).
