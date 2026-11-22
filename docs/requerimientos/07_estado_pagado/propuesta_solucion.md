# Req 07 - Estado "Pagado" y registro en bitácora: Propuesta de solución

**Fecha:** 2026-11-21
**Estado:** Propuesta para validar
**Relacionado con:** [Req 06 - Sincronizar pagos y avisar a la compañía](../06_notificacion_pago/propuesta_solucion.md)

## 1. Requerimiento

Después de sincronizar los pagos con SAP, hoy **nada cambia de estado** en SHM: la factura sigue "en orden de pago" aunque SAP ya informe que está pagada. Se quiere:

1. Que la factura y la orden **se vean como pagadas** en SHM.
2. Que el cambio quede **registrado en la bitácora**, con un texto claro.

## 2. Cómo funciona hoy

| Qué | Situación actual |
|-----|------------------|
| Sincronizar con SAP | Guarda los datos del pago (`PAGO_ESTADO`, fecha, operación, banco, cuenta, monto). **No cambia** el estado de la factura ni de la orden |
| Registrar pago (Tesorería) | Es **manual, por orden de pago**. Pasa la factura a `FACTURA_PAGADA` y, cuando todas las facturas de la orden están pagadas, la orden a `PAGADO` |
| Bitácora al registrar el pago | **No se escribe nada.** Ni el controlador de Tesorería ni los métodos que cambian el estado la llaman |
| Bitácora al sincronizar | Solo la escriben los endpoints de la API (`ACTUALIZAR_ESTADO_PAGO`). No la escriben el botón de Tesorería ni el servicio nuevo |
| Lo que ve la compañía | Los datos del pago en el detalle de la factura y el aviso por correo (Req 06). El estado sigue "en orden de pago" y el contador "Pagadas" de su inicio no se mueve |

`PAGO_ESTADO` es el dato que informa SAP; `ESTADO` es el estado del flujo en SHM. Son cosas distintas.

## 3. Opciones para que se vea como pagado

| Opción | Cómo funciona | Ventajas | Desventajas |
|--------|---------------|----------|-------------|
| **A. Marcar automático, factura por factura** | Cuando SAP dice `PAGADA` para una factura, el servicio pasa **esa factura** a `FACTURA_PAGADA`, sin esperar a las demás de la orden. Cuando todas las facturas de la orden ya están pagadas, la orden pasa a `PAGADO`. Misma regla de **Registrar pago** | Respeta que cada factura tiene su propio estado de pago y que Tesorería puede pagar alguna de la orden después. Todo queda consistente sin intervención | La decisión pasa de una persona a SAP. Como el pago en SAP no se puede anular, no hay riesgo de revertirlo después |
| ~~**B. Marcar solo órdenes completas**~~ | **Descartada.** Esperaba a que todas las facturas de la orden estuvieran pagadas | - | No sirve: cada factura tiene su estado de pago y Tesorería puede decidir pagar alguna después |
| **C. Bandeja para Tesorería** | Vista nueva **"Pagadas en SAP, por registrar"**: las facturas que SAP ya informa pagadas y que Tesorería aún no registró. Se seleccionan y se registran con un clic, con el mismo **Registrar pago** | Mantiene la confirmación humana y elimina el riesgo de olvido. No cambia estados solo | Sigue requiriendo una acción de Tesorería |
| **D. Solo visual** | Mostrar "Pagada (según SAP)" en las pantallas, sin cambiar el estado | No toca el flujo | El estado y los contadores (por ejemplo "Pagadas" del inicio de la compañía) siguen sin coincidir |

### Recomendación

**Opción A** (factura por factura), con un parámetro para apagarla. La **C** es la alternativa si se prefiere que Tesorería confirme.

- **A** sigue la realidad del proceso: cada factura se marca cuando SAP la informa pagada, y la orden pasa a `PAGADO` cuando todas sus facturas lo están. Si Tesorería decide pagar una factura después, esa queda pendiente sin afectar a las demás.
- **C** respeta lo ya decidido (Tesorería registra el pago) y resuelve el problema real: que se puede olvidar.
- Con **A**, el riesgo que se temía ya no aplica: `PAGADA` en SAP es definitivo y el pago no puede anularse después (confirmado).

Cualquiera de las opciones deja los contadores del inicio de la compañía consistentes cuando el estado pasa a `FACTURA_PAGADA` (A, B y C), cosa que **D** no logra.

## 4. Registro en la bitácora

La compañía **ve la bitácora de su factura** en el portal, como una línea de tiempo con descripción, acción, usuario y fecha. Por eso los textos están escritos para que los lea la compañía, sin términos internos.

| Cuándo | Dónde se registra | Acción | Texto propuesto |
|--------|-------------------|--------|-----------------|
| Tesorería registra el pago | Factura | `FACTURA_PAGADA` | `Factura pagada. Fecha de pago 19/11/2026, operación OP-2026-0001234, monto S/ 4,620.88.` |
| Ídem, factura sin datos de pago de SAP | Factura | `FACTURA_PAGADA` | `Factura registrada como pagada.` |
| La orden pasa a `PAGADO` | Orden de pago (solo se ve en el Portal Administrativo) | `ORDEN_PAGADA` | `Orden de pago pagada: las 8 facturas fueron registradas como pagadas.` |
| El servicio detecta que SAP informa `PAGADA` | Factura | `ACTUALIZAR_ESTADO_PAGO` | `Pago informado por SAP: factura pagada el 19/11/2026 (operación OP-2026-0001234, BCP, S/ 4,620.88).` |
| Se envía el aviso a la compañía | Factura | `AVISO_PAGO` | `Se avisó el pago por correo a la compañía.` |

**Reglas**
- **Usuario:** al registrar el pago, el de Tesorería. En lo que hace el servicio, **"Sistema"**: se guarda sin usuario (`ID_CREADOR = 0`) y el portal muestra "Sistema".
- **Una sola vez:** el servicio registra solo cuando el estado de SAP **cambia a `PAGADA`**, no en cada consulta cada 30 minutos.
- **Moneda:** el símbolo (`S/` o `US$`) sale de la moneda de la cuenta de la producción.
- **Datos vacíos:** si SAP no trae un dato (por ejemplo, el banco), ese dato no aparece en el texto.
- **El aviso** se registra además del correo en `SHM_EMAIL_LOG`, una vez por factura incluida en el correo.

### Etiqueta en el portal de la compañía

El portal solo traduce a una etiqueta amigable las acciones que son estados de la factura (por ejemplo `FACTURA_PAGADA` → "Pagada", en azul). Las demás, como `ACTUALIZAR_ESTADO_PAGO`, se muestran con el texto técnico. Se propone agregar una traducción ("Pago informado", "Aviso de pago") en la vista de la compañía.

## 5. Cambios técnicos

| Pieza | Cambio |
|-------|--------|
| `TesoreriaController.RegistrarPago` | Escribe la bitácora de cada factura y de la orden cuando pasa a `PAGADO` |
| `SincronizacionPagosService` (Req 06) | Escribe `ACTUALIZAR_ESTADO_PAGO` cuando el estado cambia a `PAGADA` y `AVISO_PAGO` por cada factura incluida en un aviso enviado. Con A, además marca como pagada cada factura que SAP informa `PAGADA` y pasa la orden a `PAGADO` cuando todas sus facturas lo están, con el usuario "Sistema" |
| Botón **Sincronizar con SAP** de Tesorería | Pasa a usar el mismo servicio (queda registrado igual) |
| Vista nueva (solo opción C) | **Tesorería → Pagadas en SAP por registrar**, con las facturas ya pagadas según SAP, selección múltiple y el mismo **Registrar pago** |
| Portal de compañías | Etiquetas amigables para las acciones nuevas de la bitácora y mostrar "Sistema" cuando el registro no tiene usuario (hoy queda en blanco) |
| Parámetro (solo A) | `SINCRONIZACION_PAGOS_MARCAR_PAGADA` (S/N) para encender o apagar el marcado automático |

No se tocan las pantallas actuales salvo el cambio de la bitácora y las etiquetas. No hay cambios en tablas.

## 6. Decisiones por confirmar

| # | Pregunta | Por qué importa |
|---|----------|-----------------|
| 1 | **Decidido:** opción **A**, marcar automático factura por factura. El parámetro `SINCRONIZACION_PAGOS_MARCAR_PAGADA` permite apagarlo | Cada factura se marca cuando SAP la informa pagada; la orden pasa a `PAGADO` cuando todas sus facturas lo están |
| 2 | **Decidido:** `PAGADA` en SAP es **definitivo**: el pago no puede anularse, porque antes pasó por varios procesos en SAP | Marcar automático (A) no tiene el riesgo de dejar pagada una factura que luego se anule |
| 3 | **Decidido:** sí, el aviso a la compañía se registra también en la bitácora (acción `AVISO_PAGO`) | Además del registro de correos (`SHM_EMAIL_LOG`), el historial de la factura muestra que se avisó |
| 4 | **Decidido:** sí, se agregan las etiquetas amigables en el portal de la compañía: `ACTUALIZAR_ESTADO_PAGO` → "Pago informado" y `AVISO_PAGO` → "Aviso de pago" (ambas en gris). Solo cambia la vista de la compañía; `FACTURA_PAGADA` ya se ve como "Pagada" | También corrige los registros `ACTUALIZAR_ESTADO_PAGO` que ya escriben hoy los endpoints de la API |
| 5 | **Decidido:** los textos de la bitácora de la sección 4 están aprobados | Es lo que verá la compañía en su historial |
| 6 | **Decidido:** cuando lo hace el sistema debe decir **"Sistema"** | Los registros del sistema se guardan sin usuario (`ID_CREADOR = 0`) y la vista de la compañía muestra "Sistema" cuando no hay nombre. Hoy esa vista deja el nombre en blanco en ese caso (el nombre llega como texto vacío, no nulo), por eso se corrige también |

## 7. Estado de la implementación (2026-11-21)

**Hecho y compilando** (solución completa, 0 errores). La lógica se probó con datos simulados; **falta probar contra Oracle y SAP**.

| Pieza | Dónde |
|-------|-------|
| Marcado automático factura por factura y orden a `PAGADO` | `SincronizacionPagosService.MarcarPagadasAsync` (servicio de pagos) |
| Parámetro `SINCRONIZACION_PAGOS_MARCAR_PAGADA` (nace **apagado**) | `db/parches/patch_20261120_sincronizacion_pagos.sql` |
| Bitácora: `FACTURA_PAGADA`, `ACTUALIZAR_ESTADO_PAGO`, `AVISO_PAGO`, `ORDEN_PAGADA` | `PagoBitacoraService` (textos en `PagoBitacoraTextos`) |
| Bitácora al registrar el pago en Tesorería | `TesoreriaController.RegistrarPago` |
| Etiquetas "Pago informado" y "Aviso de pago", y "Sistema" cuando no hay usuario | `SHM.AppWebCompaniaMedica/Views/Shared/_BitacoraPartial.cshtml` |

**Notas**
- El marcado automático **también toma las facturas que ya figuran `PAGADA` en SAP** (por ejemplo, sincronizadas con el botón de Tesorería), no solo las que el servicio detecta.
- Con el marcado apagado, el servicio sigue sincronizando, avisando (si el aviso está encendido) y registrando en la bitácora el pago informado por SAP.
- Los registros del sistema se guardan con `ID_CREADOR = 0`; los de Tesorería, con el usuario que registró.
- Para que las etiquetas y el nombre "Sistema" se vean, hay que publicar también el **Portal de Compañías**.

**Pendiente:** pasar el botón **Sincronizar con SAP** de Tesorería al servicio compartido (hoy conserva su lógica y no escribe la bitácora de "pago informado").
