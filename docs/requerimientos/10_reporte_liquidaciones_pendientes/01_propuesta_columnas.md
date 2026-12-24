# Req 10 - Reporte Excel de Liquidaciones pendientes de Orden de Pago

Pantalla: `/Liquidacion/Index` (botón "Exportar", hoy muestra "Funcionalidad en desarrollo").

## Decisiones confirmadas

| # | Tema | Decisión |
|---|------|----------|
| 1 | Alcance | Solo lo filtrado: sede del usuario (todas si no tiene sede) + combo Banco. No usa los checkbox de selección. |
| 2 | Cuentas bancarias | No se muestran (sin Cuenta Corriente ni CCI). |
| 3 | Hojas | Dos: "Resumen por Liquidación" y "Detalle de Facturas". |
| 4 | Parámetros | Ninguno. No hay modal; la descarga es directa. |

## Hoja "Resumen por Liquidación" (una fila por liquidación, igual que la grilla)

| # | Columna |
|---|---------|
| 1 | Nº |
| 2 | Cód. Liquidación |
| 3 | Tipo Médico |
| 4 | Tipo Liquidación |
| 5 | Tipo Rubro |
| 6 | Período |
| 7 | Descripción |
| 8 | Banco |
| 9 | Cant. Facturas |
| 10 | Total S/. |

Fila de totales al final (Cant. Facturas y Total S/.).

## Hoja "Detalle de Facturas" (una fila por comprobante)

| # | Columna |
|---|---------|
| 1 | Nº |
| 2 | Cód. Liquidación |
| 3 | Tipo Médico |
| 4 | Tipo Liquidación |
| 5 | Tipo Rubro |
| 6 | Período |
| 7 | Descripción |
| 8 | Cód. Producción |
| 9 | Nº Producción |
| 10 | RUC |
| 11 | Cía Médica |
| 12 | Comprobante (serie-número) |
| 13 | F. Emisión |
| 14 | Banco |
| 15 | Moneda |
| 16 | Total S/. |

Con filtros, encabezado inmovilizado y fila de totales (Total S/.).

## Nombre del archivo

`LiquidacionesPendientes_{yyyyMMdd}.xlsx`

## Pendiente

Ninguna decisión pendiente. Falta la orden "implementalo".
