# Req 09 - Diseño del reporte Excel (columnas y decisiones)

Reporte: **Detalle de facturas de las órdenes de pago generadas en un rango de fechas**.
Ubicación: `/OrdenPago/Index`. El botón "Exportar" (que hoy muestra "Funcionalidad en desarrollo") abre un **modal** con los parámetros: Sede (nombre, solo lectura), Fecha desde y Fecha hasta.

## Parámetros

| Parámetro | Comportamiento |
|---|---|
| Sede | La sede seleccionada por el usuario en la sesión. Se muestra su **nombre** en el modal, solo lectura (no se elige). Si el usuario no tiene una sede asignada, muestra "Todas las sedes". |
| Fecha inicial | Obligatoria. Se compara contra la **fecha de generación** de la orden de pago. |
| Fecha final | Obligatoria. Incluye todo el día. No puede ser menor que la inicial. |
| Rango máximo | 12 meses. Si se excede, se muestra un mensaje y no se genera el archivo. |

El reporte depende **solo de estos parámetros**: no usa los combos Banco ni Estado de la bandeja. Se incluyen las órdenes de **todos los bancos y estados**; banco y estado van como columnas para poder filtrar en Excel.

## Estructura del archivo

**Hoja 1 "Detalle de Facturas"**: una fila por comprobante, ordenadas por fecha de generación y número de orden.
Encabezado con logo, título, rango de fechas, sede, cantidad de órdenes y fecha de generación del reporte.
Fila final con totales. La hoja queda con el encabezado inmovilizado y con filtros activados.

**Hoja 2 "Resumen por Orden"**: una fila por orden de pago, con N° de orden, fecha de generación, estado, banco, cantidad de liquidaciones, cantidad de facturas, Sub Total, IGV, Imp. Renta, Total, facturas pagadas, facturas pendientes y Total Pagado. Fila final con totales.

## Columnas

Se reutilizan las columnas del Excel por orden de pago (`Tesoreria/DescargarExcelOrdenPago`) y se agregan las de la orden, para saber a qué orden pertenece cada factura.

**A. Orden de pago** (gris)

| # | Columna | Origen |
|---|---|---|
| 1 | Nº | Correlativo |
| 2 | N° Orden de Pago | `NUMERO_ORDEN_PAGO` |
| 3 | F. Generación | `FECHA_GENERACION` de la orden |
| 4 | Estado Orden | Estado de la orden (Pendiente, Aprobado, Pagado, Devuelto, Anulado...) |
| 5 | F. Aprobación | `FECHA_APROBACION` de la orden (vacío si no está aprobada) |
| 6 | Banco de la orden | Banco al que corresponde la orden |

**B. Liquidación, producción y comprobante** (gris)

| # | Columna | Origen |
|---|---|---|
| 7 | Liquidación | Número de liquidación |
| 8 | Cód. Producción | `CODIGO_PRODUCCION` |
| 9 | Nº Producción | `NUMERO_PRODUCCION` |
| 10 | Tipo Liquidación | Tipo de liquidación |
| 11 | Período | Período de la liquidación |
| 12 | RUC | RUC de la compañía médica |
| 13 | Cía Médica | Razón social |
| 14 | Cod. Acreedor | Código de acreedor SAP |
| 15 | Comprobante | `TIPO-SERIE-NUMERO` |
| 16 | F. Emisión | Fecha de emisión del comprobante |
| 17 | Estado Comprobante | Estado de la producción (Orden de Pago, Pagada, etc.) |

**C. Importes** (gris)

| # | Columna | Origen |
|---|---|---|
| 18 | Sub Total S/. | `MTO_SUBTOTAL` |
| 19 | IGV S/. | `MTO_IGV` |
| 20 | Imp. Renta S/. | `MTO_RENTA` |
| 21 | % Detracción | `PORC_DETRACCION` (guion si no tiene) |
| 22 | Detracción S/. | `MTO_DETRACCION` |
| 23 | Total S/. | `MTO_TOTAL` |

**D. SAP** (gris)

| # | Columna | Origen |
|---|---|---|
| 24 | Cód. SAP Factura | `CODSAP_CPM` |
| 25 | Cód. SAP Detracción | `CODSAP_DETRAC` |

**E. Pago informado por HHMM** (verde, igual que en Tesorería)

| # | Columna | Origen |
|---|---|---|
| 26 | Estado de Pago | Pagado / Pendiente |
| 27 | F. Pago | Fecha de operación informada por HHMM |
| 28 | Nro. Operación | Número de operación del pago |
| 29 | Descuentos S/. | Total de descuentos del pago (incluye la detracción) |
| 30 | Retención S/. | Monto de retención informado |
| 31 | Total Pagado S/. | Monto pagado |

Las columnas del grupo E van con guion (`-`) cuando la factura aún no tiene pago registrado.

## Totales

Suma de: Sub Total, IGV, Imp. Renta, Detracción, Total, Descuentos, Retención y Total Pagado.

## Decisiones (confirmadas por el usuario)

| # | Tema | Decisión |
|---|---|---|
| 1 | Fecha del rango | Fecha de generación de la orden de pago |
| 2 | Banco y Estado | No se usan: el reporte trae todo en función de sede y fechas |
| 3 | Columnas | Las 31 columnas de este documento |
| 4 | Hoja de resumen | Sí: segunda hoja con una fila por orden |
| 5 | Límite del rango | 12 meses |

## Pendiente

Ninguna decisión pendiente. Falta la autorización del usuario para programar.
