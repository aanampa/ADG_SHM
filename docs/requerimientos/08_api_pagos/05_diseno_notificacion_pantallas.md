# Req 08 — Diseño de la notificación y de las pantallas del pago

**Estado:** prototipos para aprobación (sin implementar) · **Fecha:** 02/12/2026

Complementa al [diseño técnico](03_diseno_tecnico.md). Los prototipos son páginas HTML con datos de ejemplo; ábralos en el navegador.

## 1. Prototipos

| # | Pantalla | Archivo |
|---|---|---|
| 1 | Correo: un comprobante | [01_correo_un_comprobante.html](prototipo/01_correo_un_comprobante.html) |
| 2 | Correo: varios comprobantes (factura y recibo) | [02_correo_varios_comprobantes.html](prototipo/02_correo_varios_comprobantes.html) |
| 3 | Portal de Compañías: Datos del Pago | [03_portal_compania_detalle.html](prototipo/03_portal_compania_detalle.html) |
| 4 | Portal Admin: detalle de producción | [04_admin_produccion_detalle.html](prototipo/04_admin_produccion_detalle.html) |
| 5 | Portal Admin: orden de pago con modal | [05_admin_orden_pago_modal.html](prototipo/05_admin_orden_pago_modal.html) |

## 2. Composición común del pago

Correo y pantallas usan las **mismas dos tarjetas**.

| Tarjeta del comprobante · Factura | Tarjeta del comprobante · Recibo por honorarios |
|---|---|
| Fecha de emisión, producción y sede | Fecha de emisión, producción y sede |
| Subtotal, IGV, **importe total** | Monto |
| | (−) Impuesto a la renta |
| (−) Descuentos (total, incluida la detracción) | (−) Descuentos |
| (−) Retención, solo si es mayor que 0 | |
| Fecha de pago, banco / cuenta de depósito y número de operación | Igual |
| **Monto pagado** | **Monto pagado** |

**Tarjeta "Detalle de descuentos":** grupo Descuentos y grupo Detracción, cada línea con etiqueta de tipo y referencia, y la fila de total.

## 3. Notificación por correo

Diseño según la imagen de referencia entregada por el usuario.

| Bloque | Contenido |
|---|---|
| Encabezado | "Honorarios Médicos" y "Clínica {sede}", con `SHM_SEDE.NOMBRE` de la sede de la factura (`SHM_PRODUCCION.ID_SEDE`). Si el nombre ya empieza con "Clínica", no se repite |
| Resumen | Icono de conforme, **PAGO REALIZADO**, monto pagado en grande y "Depositado el dd/mm/aaaa" |
| Saludo | Compañía y RUC |
| Tarjeta del comprobante | Insignia PAGADA; fecha de emisión; producción y sede; subtotal, IGV, importe total; descuentos (total, incluida la detracción); fecha de pago; banco y cuenta de depósito; número de operación; **monto pagado** |
| Tarjeta "Detalle de descuentos" | Grupo **Descuentos** y grupo **Detracción** (líneas `DT`); cada línea con etiqueta de tipo y referencia; fila de total |
| Cierre | Botón "Ver en el Portal" y pie de correo automático |

| Caso | Comportamiento |
|---|---|
| Referencia vacía o sin número (`DT--`) | "Sin referencia" |
| Sin descuentos | No aparece la fila "Descuentos" ni la tarjeta de detalle |
| Recibo por honorarios | La tarjeta muestra monto, impuesto a la renta, descuentos y monto pagado |
| Facturas de varias sedes | Un correo por compañía **y sede**, así el encabezado corresponde a todo su contenido |
| Varios comprobantes | El resumen suma los pagos (uno por moneda) e indica la cantidad; luego, las dos tarjetas por comprobante. La fecha solo aparece si es la misma en todos |
| Número de operación | Texto simple; se evita que el cliente de correo lo convierta en enlace de teléfono |
| Outlook de escritorio | Las esquinas redondeadas se ven rectas; el resto se mantiene |

## 4. Pantallas

Las dos tarjetas van **lado a lado** en pantallas anchas y una debajo de otra en pantallas angostas.

| Pantalla | Comportamiento |
|---|---|
| Compañías · detalle del comprobante | La sección "Datos del Pago" muestra las dos tarjetas |
| Admin · detalle de producción | Sección nueva con las dos tarjetas, la fecha del aviso y el botón "Enviar aviso de pago" |
| Admin · orden de pago | La lista agrega el importe pagado y el botón **Ver pago**, que abre un modal por factura con las dos tarjetas. Sin "Sincronizar con SAP" |

| Caso | Qué se muestra |
|---|---|
| Factura sin pago | No aparece la sección; en la orden no hay botón |
| Pago sin descuentos | Solo importes, detracción o renta y total pagado |
| Sin cuenta de depósito | "-" |
| Pago antiguo de SAP | La vista actual, sin importes ni descuentos |
| Pantalla angosta | Las tarjetas se apilan |

## 5. Notas sobre los prototipos

- Los datos son ficticios; los importes de la factura siguen la imagen de referencia.
- Imitan el estilo de cada portal; en la implementación se usan los componentes y estilos existentes.
- No se probaron en clientes de correo; la compatibilidad con Outlook se verifica al implementar.
